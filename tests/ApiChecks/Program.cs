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
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false,
        CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        WorkingDirectory = Path.GetDirectoryName(assembly)! };
    start.ArgumentList.Add(assembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"https://localhost:{port}");
    start.ArgumentList.Add("--environment"); start.ArgumentList.Add("Development");
    start.Environment["ConnectionStrings__DefaultConnection"] = settings.ConnectionString;
    start.Environment["Database__Password"] = settings.Password;
    start.Environment["Jwt__Key"] = "Integration-test-only-signing-key-0123456789-0123456789";
    start.Environment["Jwt__Issuer"] = "api-checks";
    start.Environment["Jwt__Audience"] = "api-checks";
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
        var response = await AuthPost("register", new { firstName="API", lastName="Check", email,
            password, confirmPassword=password });
        await Status(response, 200, "Register account");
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
    var token = account["accessToken"]!.GetValue<string>();
    var cookie = handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>()
        .Single(c => c.Name.EndsWith("-refresh"));
    Check(cookie.HttpOnly && cookie.Secure, "Refresh cookie is HttpOnly and Secure");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    var categoryResponse = await client.PostAsJsonAsync("/api/Category", new {categoryName="Backend", categoryDescription="API integration test"});
    await Status(categoryResponse, 201, "Create category");
    var categoryId = (await categoryResponse.Content.ReadFromJsonAsync<JsonNode>())!["id"]!.GetValue<int>();
    await Status(await client.PostAsJsonAsync("/courses", new { title=" ", categoryId, targetMinutes=60 }),400,"Blank title rejected");
    await Status(await client.PostAsJsonAsync("/courses", new { title=new string('a',101), categoryId, targetMinutes=60 }),400,"Long title rejected");
    await Status(await client.PostAsJsonAsync("/courses", new { title="C#", categoryId, targetMinutes=0 }),400,"Invalid target rejected");
    await Status(await client.PostAsJsonAsync("/courses", new { title="C#", categoryId=int.MaxValue }),400,"Missing category rejected");
    var created = await client.PostAsJsonAsync("/courses", new {title="C# REST API", categoryId, targetMinutes=120});
    await Status(created,201,"Create course");
    var course = (await created.Content.ReadFromJsonAsync<JsonNode>())!;
    var courseId = course["id"]!.GetValue<int>();
    await Status(await client.GetAsync(created.Headers.Location),200,"Course Location resolves");
    Check((await client.GetFromJsonAsync<JsonArray>("/courses"))!.Count==1,"List courses");
    await Status(await client.GetAsync("/courses?page=0"),400,"Invalid pagination rejected");
    foreach(var minutes in new[]{0,1441})
        await Status(await client.PostAsJsonAsync("/study-sessions",new {courseId,focusedMinutes=minutes}),400,"Invalid session duration rejected");
    await Status(await client.PostAsJsonAsync("/study-sessions",new {courseId=int.MaxValue,focusedMinutes=25}),400,"Missing course rejected");
    var session = await client.PostAsJsonAsync("/study-sessions",new {courseId,focusedMinutes=25});
    await Status(session,201,"Create related session");
    await Status(await client.GetAsync(session.Headers.Location),200,"Session Location resolves");
    var listed = await client.GetFromJsonAsync<JsonArray>("/study-sessions");
    Check(listed!.Count==1 && listed[0]!["courseId"]!.GetValue<int>()==courseId,"Session belongs to course");
    Check((await client.GetFromJsonAsync<JsonNode>($"/courses/{courseId}"))!["totalFocusedMinutes"]!.GetValue<int>()==25,"Course total calculated from sessions");
    client.DefaultRequestHeaders.Authorization = null;
    var other = await Register("other@example.test");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",other["accessToken"]!.GetValue<string>());
    Check((await client.GetFromJsonAsync<JsonArray>("/courses"))!.Count==0,"Courses isolated between users");
    Check((await client.GetFromJsonAsync<JsonArray>("/study-sessions"))!.Count==0,"Sessions isolated between users");
    await Status(await client.GetAsync($"/courses/{courseId}"),404,"Other user's course hidden");
    await Status(await client.PostAsJsonAsync("/study-sessions",new {courseId,focusedMinutes=25}),400,"Cannot study another user's course");
    await Status(await client.PostAsJsonAsync("/courses",new {title="Other",categoryId}),400,"Cannot use another user's category");
    client.DefaultRequestHeaders.Authorization = null;
    await Status(await AuthPost("login",new {email="PORTFOLIO@EXAMPLE.TEST",password,rememberMe=false}),200,"Login normalized email");
    await Status(await AuthPost("refresh"),200,"Refresh cookie rotation");
    await Status(await AuthPost("revoke"),204,"Logout revokes cookie");
    await Status(await AuthPost("refresh"),401,"Refresh after logout rejected");
    await Status(await AuthPost("revoke"),204,"Repeated logout succeeds");
    var spec = await client.GetFromJsonAsync<JsonNode>("/swagger/v1/swagger.json");
    Check(spec!["paths"]!["/courses"]!["post"] is not null && spec["paths"]!["/study-sessions"]!["get"] is not null,"OpenAPI documents public endpoints");
    Console.WriteLine($"PASS: all {checks} PostgreSQL API checks.");
}
finally
{
    if (api is not null)
    {
        if (!api.HasExited) api.Kill(entireProcessTree:true);
        await api.WaitForExitAsync();
        if (output is not null && errors is not null) await Task.WhenAll(output,errors);
        api.Dispose();
    }
    NpgsqlConnection.ClearAllPools();
    // Only the unique database created above can be removed here.
    await using var drop = new NpgsqlCommand($"DROP DATABASE {testDb} WITH (FORCE)",admin);
    await drop.ExecuteNonQueryAsync();
}
void Check(bool condition,string message)
{
    if(!condition) throw new Exception("FAIL: "+message);
    checks++; Console.WriteLine("PASS: "+message);
}
async Task Status(HttpResponseMessage response,int code,string message)
{
    Check((int)response.StatusCode==code,$"{message} (expected {code}, actual {(int)response.StatusCode})");
    if((int)response.StatusCode!=code) await response.Content.ReadAsStringAsync();
}
