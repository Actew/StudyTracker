using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

var connection = Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set STUDYTRACKER_TEST_CONNECTION to a local PostgreSQL connection with CREATE DATABASE permission.");
var settings = new NpgsqlConnectionStringBuilder(connection);
var testDb = "studytracker_api_test_" + Guid.NewGuid().ToString("N");
settings.Database = "postgres";
await using var admin = new NpgsqlConnection(settings.ConnectionString);
await admin.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE {testDb}", admin))
    await create.ExecuteNonQueryAsync();
settings.Database = testDb;
var checks = 0;
Process? api = null;
Task<string>? output = null, errors = null;
try
{
    await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(settings.ConnectionString).Options))
    {
        await db.Database.MigrateAsync();
        Check(!db.Database.HasPendingModelChanges(), "Fresh PostgreSQL migrations match model");
    }
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var assembly = typeof(AuthService).Assembly.Location;
    var start = new ProcessStartInfo("dotnet")
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        WorkingDirectory = Path.GetDirectoryName(assembly)!
    };
    start.ArgumentList.Add(assembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"https://localhost:{port}");
    start.ArgumentList.Add("--environment"); start.ArgumentList.Add("Development");
    start.Environment["ConnectionStrings__DefaultConnection"] = settings.ConnectionString;
    start.Environment["Database__Password"] = settings.Password;
    start.Environment["Jwt__Key"] = "Integration-test-only-signing-key-0123456789-0123456789";
    start.Environment["Jwt__Issuer"] = "api-checks";
    start.Environment["Jwt__Audience"] = "api-checks";
    start.Environment["Frontend__AllowedOrigins__0"] = "https://localhost:5173";
    api = Process.Start(start) ?? throw new Exception("Test API could not start.");
    output = api.StandardOutput.ReadToEndAsync(); errors = api.StandardError.ReadToEndAsync();
    using var handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
    using var client = new HttpClient(handler) { BaseAddress = new Uri($"https://localhost:{port}"), Timeout = TimeSpan.FromSeconds(10) };
    var ready = false;
    for (var i = 0; i < 80; i++)
    {
        if (api.HasExited) throw new Exception("Test API exited: " + await errors);
        try { ready = (await client.GetAsync("/health")).IsSuccessStatusCode; }
        catch (HttpRequestException) { }
        if (ready) break;
        await Task.Delay(250);
    }
    Check(ready, "HTTPS API connects to PostgreSQL");
    using (var swaggerHtml = await client.GetAsync("/swagger/index.html"))
    {
        var html = await swaggerHtml.Content.ReadAsStringAsync();
        Check(swaggerHtml.Headers.CacheControl?.NoStore == true, "Swagger HTML is not cached");
        Check(html.Contains("index.js?v="), "Swagger config URL changes with build");
        Check(html.Contains("/swagger/csrf.js?v="), "Swagger loads external CSRF helper");
    }
    using (var swaggerJs = await client.GetAsync("/swagger/index.js"))
    {
        var js = await swaggerJs.Content.ReadAsStringAsync();
        Check(swaggerJs.Headers.CacheControl?.NoStore == true, "Swagger configuration is not cached");
        Check(js.Contains("window.studyTrackerCsrf(request)"), "Swagger uses short JSON-safe interceptor");
    }
    using (var helperJs = await client.GetAsync("/swagger/csrf.js"))
    {
        Check(helperJs.IsSuccessStatusCode && helperJs.Headers.CacheControl?.NoStore == true &&
            (await helperJs.Content.ReadAsStringAsync()).Contains("X-CSRF-TOKEN"), "CSRF helper is served without caching");
    }

    async Task Preflight(string origin, bool allowed)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/Auth/refresh");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-token,authorization");
        using var response = await client.SendAsync(request);
        var hasOrigin = response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins);
        Check(allowed ? hasOrigin && origins!.Single() == origin : !hasOrigin,
            allowed ? "Explicit HTTPS frontend origin allowed" : "Untrusted or HTTP origin denied");
        if (allowed) Check(response.Headers.GetValues("Access-Control-Allow-Credentials").Single() == "true",
            "Cookie credentials permitted for trusted origin");
    }
    await Preflight("https://localhost:5173", true);
    await Preflight("https://untrusted.example", false);
    await Preflight("http://localhost:5173", false);
    client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
    using (var challenge = await client.GetAsync("/courses"))
    {
        Check(challenge.StatusCode == HttpStatusCode.Unauthorized &&
            challenge.Content.Headers.ContentType?.MediaType == "application/problem+json",
            "Missing access token returns 401 ProblemDetails");
        Check(challenge.Headers.WwwAuthenticate.ToString() == "Bearer", "401 advertises bearer authentication");
        Check(challenge.Headers.GetValues("Access-Control-Allow-Origin").Single() == "https://localhost:5173",
            "Frontend can read authentication errors through CORS");
        Check(challenge.Headers.GetValues("Access-Control-Expose-Headers").Single() == "Retry-After",
            "Frontend can read rate-limit retry interval");
    }
    foreach (var value in new[] { "not-a-jwt", "expired" })
    {
        var jwt = value;
        if (value == "expired")
        {
            var expired = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
                issuer: "api-checks", audience: "api-checks", notBefore: DateTime.UtcNow.AddMinutes(-10),
                expires: DateTime.UtcNow.AddSeconds(-1), signingCredentials:
                    new Microsoft.IdentityModel.Tokens.SigningCredentials(
                        new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(
                            "Integration-test-only-signing-key-0123456789-0123456789")),
                        Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256));
            jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(expired);
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var response = await client.GetAsync("/courses");
        Check(response.StatusCode == HttpStatusCode.Unauthorized &&
            response.Content.Headers.ContentType?.MediaType == "application/problem+json",
            "Invalid or expired access token returns 401 ProblemDetails without grace period");
    }
    client.DefaultRequestHeaders.Authorization = null;
    await Status(await client.GetAsync("/courses"), 401, "Anonymous courses rejected");
    await Status(await client.GetAsync("/study-sessions"), 401, "Anonymous sessions rejected");
    await Status(await client.PostAsync("/api/Auth/revoke", null), 400, "Missing CSRF rejected");
    using (var bad = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/revoke"))
    {
        bad.Headers.Add("X-CSRF-TOKEN", "invalid");
        await Status(await client.SendAsync(bad), 400, "Invalid CSRF rejected");
    }
    const string password = "Portfolio-test-only-123!";
    async Task<JsonNode> Register(string email)
    {
        var response = await AuthPost("register", new
        {
            firstName = "API",
            lastName = "Check",
            email,
            password,
            confirmPassword = password
        });
        await Status(response, 200, "Register account");
        Check(response.Headers.CacheControl?.NoStore == true, "Auth response not cached");
        var setCookie = string.Join(";", response.Headers.GetValues("Set-Cookie"));
        Check(setCookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase) &&
            setCookie.Contains("path=/", StringComparison.OrdinalIgnoreCase) &&
            !setCookie.Contains("domain=", StringComparison.OrdinalIgnoreCase), "Host-only Strict cookie policy");
        var data = (await response.Content.ReadFromJsonAsync<JsonNode>())!;
        Check(data["refreshToken"] is null, "Refresh token absent from JSON");
        return data;
    }
    async Task<HttpResponseMessage> AuthPost(string action, object? body = null)
    {
        var csrf = (await client.GetFromJsonAsync<JsonNode>("/api/Auth/csrf"))!["csrfToken"]!.GetValue<string>();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/" + action);
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
    var account = await Register("portfolio@example.test");
    using (var duplicate = await AuthPost("register", new
    {
        firstName = "API",
        lastName = "Check",
        email = "PORTFOLIO@EXAMPLE.TEST",
        password,
        confirmPassword = password
    }))
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
            duplicate.Content.Headers.ContentType?.MediaType == "application/problem+json", "Duplicate account returns 409 ProblemDetails");
    using (var denied = await AuthPost("login", new { email = "missing@example.test", password, rememberMe = false }))
        Check(denied.StatusCode == HttpStatusCode.Unauthorized &&
            denied.Content.Headers.ContentType?.MediaType == "application/problem+json", "Failed login returns generic 401 ProblemDetails");

    var token = account["accessToken"]!.GetValue<string>();
    var cookie = handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>()
        .Single(c => c.Name.EndsWith("-refresh"));
    Check(cookie.HttpOnly && cookie.Secure, "Refresh cookie is HttpOnly and Secure");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    foreach (var name in new string?[] { null, "", "   ", new string('x', 51) })
    {
        using var invalidCategory = await client.PostAsJsonAsync("/api/Category", new { categoryName = name });
        await Status(invalidCategory, 400, "Reject invalid category name");
        Check((await invalidCategory.Content.ReadFromJsonAsync<JsonNode>())?["errors"]?["CategoryName"] is not null, "Category name validation identifies field");
    }
    await Status(await client.PostAsJsonAsync("/api/Category", new { categoryName = "Too long", categoryDescription = new string('x', 201) }), 400, "Reject long category description");
    var boundaryCategory = await client.PostAsJsonAsync("/api/Category", new { categoryName = new string('N', 50), categoryDescription = new string('D', 200) });
    await Status(boundaryCategory, 201, "Accept category length boundaries");
    var boundaryData = (await boundaryCategory.Content.ReadFromJsonAsync<JsonNode>())!;
    var temporaryCategoryId = boundaryData["id"]!.GetValue<int>();
    Check(boundaryData.AsObject().Count == 3 && boundaryData["user"] is null, "Category response contains only DTO fields");
    await Status(await client.GetAsync(boundaryCategory.Headers.Location), 200, "Category Location resolves");
    await Status(await client.PutAsJsonAsync($"/api/Category/{temporaryCategoryId}", new { categoryName = "   " }), 400, "Reject blank name on update");
    await Status(await client.PutAsJsonAsync($"/api/Category/{temporaryCategoryId}", new { categoryName = "Renamed", categoryDescription = new string('x', 201) }), 400, "Reject long description on update");
    await Status(await client.PutAsJsonAsync($"/api/Category/{temporaryCategoryId}", new { categoryName = "  Renamed  ", categoryDescription = (string?)null }), 204, "Update category with null description");
    var normalizedCategory = (await client.GetFromJsonAsync<JsonNode>($"/api/Category/{temporaryCategoryId}"))!;
    Check(normalizedCategory["categoryName"]!.GetValue<string>() == "Renamed" && normalizedCategory["categoryDescription"]!.GetValue<string>() == "", "Category update trims name and stores empty optional description");
    await Status(await client.PutAsJsonAsync($"/api/Category/{temporaryCategoryId}", new { categoryName = "Renamed", categoryDescription = "  Notes  " }), 204, "Update description");
    Check((await client.GetFromJsonAsync<JsonNode>($"/api/Category/{temporaryCategoryId}"))!["categoryDescription"]!.GetValue<string>() == "Notes", "Description is trimmed");
    await Status(await client.DeleteAsync($"/api/Category/{temporaryCategoryId}"), 204, "Delete unused category");
    await Status(await client.DeleteAsync($"/api/Category/{temporaryCategoryId}"), 404, "Deleting missing category returns 404");
    await Status(await client.GetAsync($"/api/Category/{temporaryCategoryId}"), 404, "Missing category returns 404");
    await Status(await client.PutAsJsonAsync($"/api/Category/{temporaryCategoryId}", new { categoryName = "Missing" }), 404, "Updating missing category returns 404");
    await Status(await client.GetAsync("/api/Category/0"), 400, "Reject nonpositive category id");
    var optionalCategory = await client.PostAsJsonAsync("/api/Category", new { categoryName = "  Optional  " });
    await Status(optionalCategory, 201, "Create category without description");
    var optionalData = (await optionalCategory.Content.ReadFromJsonAsync<JsonNode>())!;
    Check(optionalData["categoryName"]!.GetValue<string>() == "Optional" && optionalData["categoryDescription"]!.GetValue<string>() == "", "Create trims name and normalizes omitted description");
    await Status(await client.DeleteAsync($"/api/Category/{optionalData["id"]!.GetValue<int>()}"), 204, "Clean up optional category fixture");
    var categoryResponse = await client.PostAsJsonAsync("/api/Category", new { categoryName = "Backend", categoryDescription = "API integration test" });
    await Status(categoryResponse, 201, "Create category");
    var categoryId = (await categoryResponse.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    await Status(await client.PostAsJsonAsync("/courses", new { title = " ", categoryId, targetMinutes = 60 }), 400, "Blank title rejected");
    await Status(await client.PostAsJsonAsync("/courses", new { title = new string('a', 101), categoryId, targetMinutes = 60 }), 400, "Long title rejected");
    await Status(await client.PostAsJsonAsync("/courses", new { title = "C#", categoryId, targetMinutes = 0 }), 400, "Invalid target rejected");
    await Status(await client.PostAsJsonAsync("/courses", new { title = "C#", categoryId = int.MaxValue }), 400, "Missing category rejected");
    var created = await client.PostAsJsonAsync("/courses", new { title = "C# REST API", categoryId, targetMinutes = 120 });
    await Status(created, 201, "Create course");
    var course = (await created.Content.ReadFromJsonAsync<JsonNode>())!;
    var courseId = course["id"]!.GetValue<int>();
    await Status(await client.GetAsync(created.Headers.Location), 200, "Course Location resolves");
    Check((await client.GetFromJsonAsync<JsonArray>("/courses"))!.Count == 1, "List courses");
    using (var inUseCategory = await client.DeleteAsync($"/api/Category/{categoryId}"))
    {
        await Status(inUseCategory, 409, "Active studies prevent category deletion");
        Check(inUseCategory.Content.Headers.ContentType?.MediaType == "application/problem+json", "Category conflict uses ProblemDetails");
    }

    await Status(await client.GetAsync("/courses?page=0"), 400, "Invalid pagination rejected");
    foreach (var minutes in new[] { 0, 1441 })
        await Status(await client.PostAsJsonAsync("/study-sessions", new { courseId, focusedMinutes = minutes }), 400, "Invalid session duration rejected");
    await Status(await client.PostAsJsonAsync("/study-sessions", new { courseId = int.MaxValue, focusedMinutes = 25 }), 400, "Missing course rejected");
    var session = await client.PostAsJsonAsync("/study-sessions", new { courseId, focusedMinutes = 25 });
    await Status(session, 201, "Create related session");
    await Status(await client.GetAsync(session.Headers.Location), 200, "Session Location resolves");
    var listed = await client.GetFromJsonAsync<JsonArray>("/study-sessions");
    Check(listed!.Count == 1 && listed[0]!["courseId"]!.GetValue<int>() == courseId, "Session belongs to course");
    Check((await client.GetFromJsonAsync<JsonNode>($"/courses/{courseId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 25, "Course total calculated from sessions");
    await Status(await client.PostAsJsonAsync("/api/Study", new { title = "Invalid legacy payload", categoryId, targetMinutes = 60, focusedMinutes = 99 }), 400, "Create rejects obsolete focusedMinutes field");
    var studyResponse = await client.PostAsJsonAsync("/api/Study", new { title = "Study DTO contract", categoryId, targetMinutes = 60 });
    await Status(studyResponse, 201, "Legacy study create returns response DTO");
    var studyData = (await studyResponse.Content.ReadFromJsonAsync<JsonNode>())!;
    var studyId = studyData["id"]!.GetValue<int>();
    Check(studyData["categoryId"]!.GetValue<int>() == categoryId && studyData["totalFocusedMinutes"]!.GetValue<int>() == 0 && studyData["category"] is null,
        "Study DTO includes category ID and computed total without entity graph");
    var firstSession = await client.PostAsJsonAsync("/study-sessions", new { courseId = studyId, focusedMinutes = 10 });
    await Status(firstSession, 201, "Record first study session");
    var firstSessionId = (await firstSession.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    await Status(await client.PostAsJsonAsync("/study-sessions", new { courseId = studyId, focusedMinutes = 5 }), 201, "Record second study session");
    Check((await client.GetFromJsonAsync<JsonNode>($"/api/Study/{studyId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 15, "Study detail sums both sessions");
    var studyPage = await client.GetFromJsonAsync<JsonNode>("/api/Study");
    Check(studyPage!["items"]!.AsArray().Single(x => x!["id"]!.GetValue<int>() == studyId)!["totalFocusedMinutes"]!.GetValue<int>() == 15, "Study list uses same computed DTO");
    await Status(await client.PutAsJsonAsync($"/api/Study/{studyId}", new { title = "Invalid update", categoryId, targetMinutes = 60, focusedMinutes = 999 }), 400, "Update rejects obsolete focusedMinutes field");
    await Status(await client.PutAsJsonAsync($"/api/Study/{studyId}", new { title = "Renamed", categoryId, targetMinutes = 90, isCompleted = false }), 204, "Update study metadata");
    using (var invalidSelection = await client.PutAsJsonAsync($"/api/Study/{studyId}", new { title = "Must not change", categoryId = int.MaxValue, targetMinutes = 90 }))
    {
        await Status(invalidSelection, 400, "Invalid category differs from missing study");
        Check((await invalidSelection.Content.ReadFromJsonAsync<JsonNode>())?["errors"]?["CategoryId"] is not null, "Invalid category identifies CategoryId field");
    }
    await Status(await client.PutAsJsonAsync("/api/Study/2147483647", new { title = "Missing", categoryId = int.MaxValue, targetMinutes = 90 }), 404, "Missing study is 404 before category validation");
    Check((await client.GetFromJsonAsync<JsonNode>($"/api/Study/{studyId}"))!["title"]!.GetValue<string>() == "Renamed", "Rejected category update preserves study");

    Check((await client.GetFromJsonAsync<JsonNode>($"/api/Study/{studyId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 15, "Metadata update cannot overwrite duration");
    await Status(await client.DeleteAsync($"/api/StudySession/{firstSessionId}"), 204, "Delete one session");
    Check((await client.GetFromJsonAsync<JsonNode>($"/api/Study/{studyId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 5 &&
        (await client.GetFromJsonAsync<JsonNode>($"/courses/{studyId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 5, "Study and Course totals follow session deletion");

    var archiveCategory = await client.PostAsJsonAsync("/api/Category", new { categoryName = "Archive only" });
    await Status(archiveCategory, 201, "Create archive-only category fixture");
    var archiveCategoryId = (await archiveCategory.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    var archiveCourse = await client.PostAsJsonAsync("/courses", new { title = "Archive fixture", categoryId = archiveCategoryId, targetMinutes = 60 });
    await Status(archiveCourse, 201, "Create archive-only study fixture");
    var archiveStudyId = (await archiveCourse.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    await Status(await client.DeleteAsync($"/api/Study/{archiveStudyId}"), 204, "Archive fixture study");
    await Status(await client.DeleteAsync($"/api/Category/{archiveCategoryId}"), 409, "Archived studies alone prevent category deletion");

    // Full HTTP archive/restore flow preserves history and enforces read-only archives.
    await Status(await client.PostAsync($"/api/Study/{archiveStudyId}/restore", null), 204, "Restore archive fixture over HTTP");
    var archiveSession = await client.PostAsJsonAsync("/study-sessions", new { courseId = archiveStudyId, focusedMinutes = 25 });
    await Status(archiveSession, 201, "Record session before archiving");
    var archiveSessionId = (await archiveSession.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    var historyBefore = (await client.GetFromJsonAsync<JsonNode>("/api/Study/stats"))!;
    await Status(await client.DeleteAsync($"/api/Study/{archiveStudyId}"), 204, "Archive populated study over HTTP");
    await Status(await client.GetAsync($"/courses/{archiveStudyId}"), 404, "Archive is absent from active Course detail");
    await Status(await client.GetAsync($"/api/Study/{archiveStudyId}"), 404, "Archive is absent from active Study detail");
    var archivedPage = await client.GetFromJsonAsync<JsonNode>($"/api/Study?isArchived=true&categoryId={archiveCategoryId}");
    Check(archivedPage!["items"]!.AsArray().Single()!["id"]!.GetValue<int>() == archiveStudyId, "Archived list includes owner study");
    await Status(await client.PostAsJsonAsync("/study-sessions", new { courseId = archiveStudyId, focusedMinutes = 10 }), 400, "Archived study rejects new session over HTTP");
    await Status(await client.PutAsJsonAsync($"/api/Study/{archiveStudyId}", new { title = "Blocked edit", categoryId = archiveCategoryId, targetMinutes = 60 }), 404, "Archived study rejects metadata edits over HTTP");
    await Status(await client.GetAsync($"/study-sessions/{archiveSessionId}"), 200, "Archived session history remains readable");
    var historyAfter = (await client.GetFromJsonAsync<JsonNode>("/api/Study/stats"))!;
    Check(JsonNode.DeepEquals(historyBefore, historyAfter), "HTTP archive preserves all historical totals");
    await Status(await client.PostAsync($"/api/Study/{archiveStudyId}/restore", null), 204, "Owner restores populated study over HTTP");
    await Status(await client.PostAsync($"/api/Study/{archiveStudyId}/restore", null), 204, "Repeated HTTP restore succeeds");
    Check((await client.GetFromJsonAsync<JsonNode>($"/courses/{archiveStudyId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 25, "Restored course retains recorded time");
    await Status(await client.PostAsJsonAsync("/study-sessions", new { courseId = archiveStudyId, focusedMinutes = 10 }), 201, "Restored study accepts another session");
    Check((await client.GetFromJsonAsync<JsonNode>($"/courses/{archiveStudyId}"))!["totalFocusedMinutes"]!.GetValue<int>() == 35, "Restored total includes old and new sessions");
    await Status(await client.DeleteAsync($"/api/Study/{archiveStudyId}"), 204, "Keep archived fixture for ownership checks");

    // Combining filters with stable ordering must paginate the filtered set, not the whole table.
    var queryCategoryResponse = await client.PostAsJsonAsync("/api/Category", new { categoryName = "Combined queries" });
    await Status(queryCategoryResponse, 201, "Create combined-query category");
    var queryCategory = (await queryCategoryResponse.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    async Task<int> QueryStudy(string title, int target, bool completed = false, int? category = null)
    {
        using var response = await client.PostAsJsonAsync("/api/Study", new { title, categoryId = category ?? queryCategory, targetMinutes = target });
        await Status(response, 201, "Create query fixture");
        var id = (await response.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
        if (completed) await Status(await client.PutAsJsonAsync($"/api/Study/{id}", new { title, categoryId = category ?? queryCategory, targetMinutes = target, isCompleted = true }), 204, "Complete query fixture");
        return id;
    }
    var gamma = await QueryStudy("QueryCase Gamma", 30);
    var beta = await QueryStudy("QueryCase Beta", 20);
    var alpha = await QueryStudy("QueryCase Alpha", 10);
    var alphaTie = await QueryStudy("QueryCase Alpha", 40);
    await QueryStudy("QueryCase Completed", 50, true);
    await QueryStudy("QueryCase Other category", 60, category: categoryId);
    var hidden = await QueryStudy("QueryCase Archived", 70);
    await Status(await client.DeleteAsync($"/api/Study/{hidden}"), 204, "Archive query fixture");
    var query = $"/api/Study?categoryId={queryCategory}&isCompleted=false&search=%20qUeRyCaSe%20&sortBy=title&pageSize=2";
    int[] Ids(JsonNode page) => page["items"]!.AsArray().Select(item => item!["id"]!.GetValue<int>()).ToArray();
    var pageOne = (await client.GetFromJsonAsync<JsonNode>(query + "&sortDirection=asc&pageNumber=1"))!;
    var pageTwo = (await client.GetFromJsonAsync<JsonNode>(query + "&sortDirection=asc&pageNumber=2"))!;
    Check(Ids(pageOne).SequenceEqual(new[] { alpha, alphaTie }) && Ids(pageTwo).SequenceEqual(new[] { beta, gamma }), "Combined category/completion/search filters sort and paginate correctly");
    Check(pageOne["totalCount"]!.GetValue<int>() == 4 && pageOne["totalPages"]!.GetValue<int>() == 2 && pageOne["pageSize"]!.GetValue<int>() == 2 && pageTwo["pageNumber"]!.GetValue<int>() == 2, "Pagination metadata describes filtered results");
    Check(Ids(pageOne).Intersect(Ids(pageTwo)).Count() == 0, "Equal sort keys do not duplicate or skip records across pages");
    var descendingOne = (await client.GetFromJsonAsync<JsonNode>(query + "&sortDirection=desc&pageNumber=1"))!;
    var descendingTwo = (await client.GetFromJsonAsync<JsonNode>(query + "&sortDirection=desc&pageNumber=2"))!;
    Check(Ids(descendingOne).SequenceEqual(new[] { gamma, beta }) && Ids(descendingTwo).SequenceEqual(new[] { alpha, alphaTie }), "Descending order retains deterministic ID tie-breaks");
    var numeric = (await client.GetFromJsonAsync<JsonNode>(query.Replace("sortBy=title", "sortBy=targetMinutes") + "&sortDirection=asc&pageNumber=2"))!;
    Check(Ids(numeric).SequenceEqual(new[] { gamma, alphaTie }), "Numeric sorting works with filters and second page");
    var beyond = (await client.GetFromJsonAsync<JsonNode>(query + "&pageNumber=3"))!;
    Check(Ids(beyond).Length == 0 && beyond["totalCount"]!.GetValue<int>() == 4 && beyond["totalPages"]!.GetValue<int>() == 2, "Page beyond filtered results is empty with stable totals");
    var archivedQuery = (await client.GetFromJsonAsync<JsonNode>(query + "&isArchived=true&pageNumber=1"))!;
    Check(Ids(archivedQuery).SequenceEqual(new[] { hidden }), "Archive filter composes with other query options");

    client.DefaultRequestHeaders.Authorization = null;
    var other = await Register("other@example.test");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", other["accessToken"]!.GetValue<string>());
    Check((await client.GetFromJsonAsync<JsonArray>("/courses"))!.Count == 0, "Courses isolated between users");
    Check((await client.GetFromJsonAsync<JsonArray>("/api/Category"))!.Count == 0, "Categories isolated between users");
    await Status(await client.GetAsync($"/api/Category/{categoryId}"), 404, "Other user's category is hidden");
    await Status(await client.PutAsJsonAsync($"/api/Category/{categoryId}", new { categoryName = "Intrusion" }), 404, "Cannot update another user's category");
    await Status(await client.DeleteAsync($"/api/Category/{categoryId}"), 404, "Cannot delete another user's category");
    await Status(await client.PutAsJsonAsync($"/api/Study/{studyId}", new { title = "Intrusion", categoryId, targetMinutes = 60 }), 404, "Other user's study update hides existence");

    Check((await client.GetFromJsonAsync<JsonArray>("/study-sessions"))!.Count == 0, "Sessions isolated between users");
    await Status(await client.GetAsync($"/courses/{courseId}"), 404, "Other user's course hidden");
    await Status(await client.PostAsJsonAsync("/study-sessions", new { courseId, focusedMinutes = 25 }), 400, "Cannot study another user's course");
    await Status(await client.PostAsJsonAsync("/courses", new { title = "Other", categoryId }), 400, "Cannot use another user's category");
    await Status(await client.GetAsync($"/api/Study/{studyId}"), 404, "Cannot read foreign Study detail");
    await Status(await client.DeleteAsync($"/api/Study/{studyId}"), 404, "Cannot archive another user's study");
    await Status(await client.PostAsync($"/api/Study/{archiveStudyId}/restore", null), 404, "Cannot restore another user's archived study");
    await Status(await client.GetAsync($"/study-sessions/{archiveSessionId}"), 404, "Cannot read another user's session detail");
    await Status(await client.DeleteAsync($"/api/StudySession/{archiveSessionId}"), 404, "Cannot delete another user's session");
    Check((await client.GetFromJsonAsync<JsonNode>(query + "&pageNumber=1"))!["totalCount"]!.GetValue<int>() == 0, "Combined queries cannot expose another user's matching studies");
    Check((await client.GetFromJsonAsync<JsonNode>("/api/Study?isArchived=true"))!["totalCount"]!.GetValue<int>() == 0, "Archived lists isolate users over HTTP");
    Check((await client.GetFromJsonAsync<JsonNode>("/api/Study/stats"))!["totalFocusedMinutes"]!.GetValue<int>() == 0, "Reports cannot expose another user's time");
    client.DefaultRequestHeaders.Authorization = null;
    await Status(await AuthPost("login", new { email = "PORTFOLIO@EXAMPLE.TEST", password, rememberMe = false }), 200, "Login normalized email");
    var beforeRotation = handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>().Single(c => c.Name.EndsWith("-refresh"));
    var oldValue = beforeRotation.Value;
    var oldExpiry = beforeRotation.Expires;
    await Status(await AuthPost("refresh"), 200, "Refresh cookie rotation");
    var afterRotation = handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>().Single(c => c.Name.EndsWith("-refresh"));
    Check(afterRotation.Value != oldValue && afterRotation.Expires == oldExpiry, "Rotation replaces cookie without extending session lifetime");

    await Status(await AuthPost("revoke"), 204, "Logout revokes cookie");
    await Status(await AuthPost("refresh"), 401, "Refresh after logout rejected");
    await Status(await AuthPost("revoke"), 204, "Repeated logout succeeds");
    Check(!handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>().Any(c => c.Name.EndsWith("-refresh")), "Logout clears refresh cookie");
    handler.CookieContainer.Add(client.BaseAddress, new Cookie("__Host-studytarcker-refresh", "invalid-test-token", "/") { Secure = true });
    using (var invalidRefresh = await AuthPost("refresh"))
        Check(invalidRefresh.StatusCode == HttpStatusCode.Unauthorized &&
            invalidRefresh.Content.Headers.ContentType?.MediaType == "application/problem+json", "Invalid refresh returns 401 ProblemDetails");
    Check(!handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>().Any(c => c.Name.EndsWith("-refresh")), "Invalid refresh cookie is deleted");

    var spec = await client.GetFromJsonAsync<JsonNode>("/swagger/v1/swagger.json");
    Check(spec!["paths"]!["/courses"]!["post"] is not null && spec["paths"]!["/study-sessions"]!["get"] is not null, "OpenAPI documents public endpoints");
    Check((spec!["paths"]!["/courses"]!["get"]!["security"]?.AsArray().Count ?? 0) > 0, "Swagger marks protected endpoints as Bearer");
    Check((spec["paths"]!["/api/Auth/login"]!["post"]!["security"]?.AsArray().Count ?? 0) == 0, "Swagger login does not require Bearer");
    Check((spec["paths"]!["/health"]!["get"]!["security"]?.AsArray().Count ?? 0) == 0, "Swagger health is anonymous");
    Check(spec["paths"]!["/api/Auth/csrf"]!["get"]!["responses"]!["200"] is not null, "Swagger describes CSRF success");
    Check(spec["paths"]!["/courses"]!["post"]!["responses"]!["201"] is not null, "Swagger describes creation as 201");
    var allErrorsDocumented = true;
    foreach (var path in spec["paths"]!.AsObject())
        foreach (var operation in path.Value!.AsObject())
        {
            if (operation.Value?["responses"] is not JsonObject responses) continue;
            foreach (var response in responses)
                if (int.TryParse(response.Key, out var code) && code >= 400)
                    allErrorsDocumented &= response.Value?["content"]?["application/problem+json"]?["schema"] is not null;
        }
    Check(allErrorsDocumented, "Every documented error uses ProblemDetails media type and schema");
    Check(spec["components"]!["schemas"]!["ProblemDetails"]!["properties"]!["traceId"] is not null, "Swagger documents error traceId");
    Check(spec["paths"]!["/api/Auth/login"]!["post"]!["responses"]!["429"]!["headers"]!["Retry-After"] is not null, "Swagger describes rate-limit retry header");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    foreach (var period in new[] { "today", "week" })
    {
        var path = $"/api/Study/stats/{period}";
        Check(spec["paths"]![path]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>().EndsWith("/DateRangeStatsDto"), "Swagger statistics use actual DateRangeStatsDto");
        var zoneParameter = spec["paths"]![path]!["get"]!["parameters"]!.AsArray().Single(p => string.Equals(p!["name"]!.GetValue<string>(), "TimeZoneId", StringComparison.OrdinalIgnoreCase))!;
        Check(zoneParameter["required"]?.GetValue<bool>() != true && zoneParameter["schema"]!["default"]!.GetValue<string>() == "UTC", "Swagger describes optional time zone with UTC default");
        var actual = (await client.GetFromJsonAsync<JsonNode>(path))!.AsObject();
        Check(actual["timeZoneId"]!.GetValue<string>() == "UTC", "Omitted time zone defaults to UTC");
        Check(actual.Select(k => k.Key).ToHashSet().SetEquals(new[] { "totalSessions", "totalFocusedMinutes", "totalStudies", "focusRate", "totalTargetMinutes", "timeZoneId", "periodStartUtc", "periodEndUtcExclusive" }), "Statistics response matches documented fields");
    }
    foreach (var period in new[] { "today", "week" })
    {
        var localStats = await client.GetFromJsonAsync<JsonNode>($"/api/Study/stats/{period}?timeZoneId=Europe%2FIstanbul");
        Check(localStats!["timeZoneId"]!.GetValue<string>() == "Europe/Istanbul", "Report reflects requested user time zone");
        Check(localStats["periodStartUtc"]!.GetValue<string>().EndsWith("Z") && localStats["periodEndUtcExclusive"]!.GetValue<string>().EndsWith("Z"), "Report boundaries are UTC");
        foreach (var invalidZone in new[] { "Invalid%2FZone", "", "Turkey%20Standard%20Time" })
        {
            using var invalid = await client.GetAsync($"/api/Study/stats/{period}?timeZoneId={invalidZone}");
            await Status(invalid, 400, "Invalid or blank time zone returns validation error");
            Check((await invalid.Content.ReadFromJsonAsync<JsonNode>())?["errors"]?["TimeZoneId"] is not null, "Time zone error identifies field");
        }
    }
    foreach (var path in new[] { "/courses/2147483647", "/study-sessions/2147483647", "/api/Study/2147483647", "/api/StudySession/2147483647", "/does-not-exist" })
        await Status(await client.GetAsync(path), 404, "Missing resource returns ProblemDetails");
    await Status(await client.PutAsync("/courses", null), 405, "Unsupported method returns ProblemDetails");
    using (var wrongType = new StringContent("body", System.Text.Encoding.UTF8, "text/plain"))
        await Status(await client.PostAsync("/courses", wrongType), 415, "Unsupported content type returns ProblemDetails");
    using (var malformed = new StringContent("{", System.Text.Encoding.UTF8, "application/json"))
    {
        var response = await client.PostAsync("/courses", malformed);
        await Status(response, 400, "Malformed JSON returns validation ProblemDetails");
        Check((await response.Content.ReadFromJsonAsync<JsonNode>())?["errors"]?.AsObject().Count > 0, "Malformed JSON identifies input error");
    }
    var badIdentity = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(issuer: "api-checks", audience: "api-checks",
        notBefore: DateTime.UtcNow.AddMinutes(-1), expires: DateTime.UtcNow.AddMinutes(5), signingCredentials:
        new Microsoft.IdentityModel.Tokens.SigningCredentials(new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes("Integration-test-only-signing-key-0123456789-0123456789")), Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256));
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(badIdentity));
    using (var identityFailure = await client.GetAsync("/courses"))
    {
        await Status(identityFailure, 401, "Missing user claim is handled by exception middleware");
        Check(identityFailure.Headers.GetValues("Access-Control-Allow-Origin").Single() == "https://localhost:5173", "Exception response preserves credentialed CORS");
    }
    Console.WriteLine($"PASS: all {checks} PostgreSQL API checks.");
}
finally
{
    if (api is not null)
    {
        if (!api.HasExited) api.Kill(entireProcessTree: true);
        await api.WaitForExitAsync();
        if (output is not null && errors is not null) await Task.WhenAll(output, errors);
        api.Dispose();
    }
    NpgsqlConnection.ClearAllPools();
    // Only the unique database created above can be removed here.
    await using var drop = new NpgsqlCommand($"DROP DATABASE {testDb} WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}
void Check(bool condition, string message)
{
    if (!condition) throw new Exception("FAIL: " + message);
    checks++; Console.WriteLine("PASS: " + message);
}
async Task Status(HttpResponseMessage response, int code, string message)
{
    Check((int)response.StatusCode == code, $"{message} (expected {code}, actual {(int)response.StatusCode})");
    if (code >= 400)
    {
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Check(response.Content.Headers.ContentType?.MediaType == "application/problem+json", "Error media type is standardized");
        Check(json["status"]!.GetValue<int>() == code && json["title"] is not null &&
            json["instance"] is not null && json["traceId"] is not null, "Error body has common status, title, instance and traceId");
        Check(json["statusCode"] is null && json["message"] is null, "Legacy error envelope is absent");
    }
}
