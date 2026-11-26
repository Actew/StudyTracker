using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace StudyTracker.API.Tests.Infrastructure;

public sealed class ApiClient(HttpClient http, CookieContainer cookies) : IDisposable
{
    public const string Password = "Test-only-password-123!";

    public HttpClient Http { get; } = http;

    public CookieContainer Cookies { get; } = cookies;

    public Cookie? RefreshCookie =>
        Cookies.GetCookies(Http.BaseAddress!).FirstOrDefault(c => c.Name.EndsWith("-refresh"));

    public void UseToken(string? token) =>
        Http.DefaultRequestHeaders.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);

    public async Task<HttpResponseMessage> PostAuthAsync(string action, object? body = null)
    {
        var csrf = await Http.GetFromJsonAsync<JsonNode>("/api/Auth/csrf");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/" + action);
        request.Headers.Add("X-CSRF-TOKEN", csrf!["csrfToken"]!.GetValue<string>());
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostRegisterAsync(string email) =>
        PostAuthAsync("register", new
        {
            firstName = "Test",
            lastName = "User",
            email,
            password = Password,
            confirmPassword = Password
        });

    public Task<HttpResponseMessage> PostLoginAsync(string email, string password = Password) =>
        PostAuthAsync("login", new { email, password, rememberMe = false });

    public async Task<JsonNode> RegisterAsync(string email)
    {
        using var response = await PostRegisterAsync(email);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    public async Task<int> CreateCategoryAsync(string name = "Test")
    {
        using var response = await Http.PostAsJsonAsync("/api/Category", new { categoryName = name });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return await response.ReadIdAsync();
    }

    public async Task<int> CreateCourseAsync(int categoryId, string title = "Course", int targetMinutes = 60)
    {
        using var response = await Http.PostAsJsonAsync("/courses", new { title, categoryId, targetMinutes });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return await response.ReadIdAsync();
    }

    public async Task<int> CreateSessionAsync(int courseId, int focusedMinutes)
    {
        using var response = await Http.PostAsJsonAsync("/study-sessions", new { courseId, focusedMinutes });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return await response.ReadIdAsync();
    }

    public async Task<JsonNode> GetJsonAsync(string url) =>
        (await Http.GetFromJsonAsync<JsonNode>(url))!;

    public void Dispose() => Http.Dispose();
}
