using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class CourseEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Create_ValidatesInput()
    {
        using var client = await api.CreateUserClientAsync();
        var categoryId = await client.CreateCategoryAsync();

        await PostCourseAsync(client, new { title = " ", categoryId, targetMinutes = 60 }, HttpStatusCode.BadRequest);
        await PostCourseAsync(client, new { title = new string('a', 101), categoryId, targetMinutes = 60 }, HttpStatusCode.BadRequest);
        await PostCourseAsync(client, new { title = "C#", categoryId, targetMinutes = 0 }, HttpStatusCode.BadRequest);
        await PostCourseAsync(client, new { title = "C#", categoryId = int.MaxValue }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_ReturnsLocation()
    {
        using var client = await api.CreateUserClientAsync();
        var categoryId = await client.CreateCategoryAsync();

        using var response = await client.Http.PostAsJsonAsync("/courses", new { title = "C# REST API", categoryId, targetMinutes = 120 });

        await response.AssertStatusAsync(HttpStatusCode.Created);
        await client.Http.GetAsync(response.Headers.Location).AssertStatusAsync(HttpStatusCode.OK);
        Assert.Single((await client.Http.GetFromJsonAsync<JsonArray>("/courses"))!);
    }

    [Theory]
    [InlineData("/courses?page=0")]
    [InlineData("/courses?page=2147483647&pageSize=100")]
    [InlineData("/api/Study?pageNumber=2147483647&pageSize=50")]
    [InlineData("/api/StudySession?page=0")]
    public async Task List_RejectsInvalidPage(string path)
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.GetAsync(path).AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateArchiveAndRestore_UseCourseRoutes()
    {
        using var client = await api.CreateUserClientAsync();
        var categoryId = await client.CreateCategoryAsync();
        var id = await client.CreateCourseAsync(categoryId);
        await client.CreateSessionAsync(id, 5);

        await client.Http.PutAsJsonAsync($"/courses/{id}", new { title = "Updated", categoryId, targetMinutes = 90, isCompleted = true })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.True((await client.GetJsonAsync($"/courses/{id}"))["isCompleted"]!.GetValue<bool>());
        Assert.True((await client.GetJsonAsync($"/api/Study/{id}"))["isCompleted"]!.GetValue<bool>());

        await client.Http.DeleteAsync($"/courses/{id}").AssertStatusAsync(HttpStatusCode.NoContent);
        await client.Http.GetAsync($"/courses/{id}").AssertStatusAsync(HttpStatusCode.NotFound);

        await client.Http.PostAsync($"/courses/{id}/restore", null).AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(5, (await client.GetJsonAsync($"/courses/{id}"))["totalFocusedMinutes"]!.GetValue<int>());
    }

    [Fact]
    public async Task SessionLists_AreBoundedAndShareOrder()
    {
        using var client = await api.CreateUserClientAsync();
        var courseId = await client.CreateCourseAsync(await client.CreateCategoryAsync());
        var deleted = await client.CreateSessionAsync(courseId, 1);
        await client.Http.DeleteAsync($"/study-sessions/{deleted}").AssertStatusAsync(HttpStatusCode.NoContent);
        for (var i = 0; i < 22; i++)
            await client.CreateSessionAsync(courseId, 1);

        var page = await SessionIdsAsync(client, "/study-sessions?page=1&pageSize=10");
        var legacyPage = await SessionIdsAsync(client, "/api/StudySession?page=1&pageSize=10");
        var legacyPageTwo = await SessionIdsAsync(client, "/api/StudySession?page=2&pageSize=10");
        var legacyAll = await SessionIdsAsync(client, "/api/StudySession");

        Assert.Equal(10, page.Length);
        Assert.Equal(page, legacyPage);
        Assert.Equal(10, legacyPageTwo.Length);
        Assert.Empty(legacyPage.Intersect(legacyPageTwo));
        Assert.Equal(22, legacyAll.Length);
    }

    private static async Task<int[]> SessionIdsAsync(ApiClient client, string url) =>
        (await client.Http.GetFromJsonAsync<JsonArray>(url))!.Select(s => s!["id"]!.GetValue<int>()).ToArray();

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public async Task CreateSession_RejectsInvalidDuration(int minutes)
    {
        using var client = await api.CreateUserClientAsync();
        var courseId = await client.CreateCourseAsync(await client.CreateCategoryAsync());

        await client.Http.PostAsJsonAsync("/study-sessions", new { courseId, focusedMinutes = minutes })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateSession_RejectsMissingCourse()
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.PostAsJsonAsync("/study-sessions", new { courseId = int.MaxValue, focusedMinutes = 25 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateSession_AddsToCourseTotal()
    {
        using var client = await api.CreateUserClientAsync();
        var courseId = await client.CreateCourseAsync(await client.CreateCategoryAsync());

        using var response = await client.Http.PostAsJsonAsync("/study-sessions", new { courseId, focusedMinutes = 25 });

        await response.AssertStatusAsync(HttpStatusCode.Created);
        await client.Http.GetAsync(response.Headers.Location).AssertStatusAsync(HttpStatusCode.OK);
        var session = Assert.Single((await client.Http.GetFromJsonAsync<JsonArray>("/study-sessions"))!);
        Assert.Equal(courseId, session!["courseId"]!.GetValue<int>());
        Assert.Equal(25, (await client.GetJsonAsync($"/courses/{courseId}"))["totalFocusedMinutes"]!.GetValue<int>());
    }

    private static Task PostCourseAsync(ApiClient client, object body, HttpStatusCode expected) =>
        client.Http.PostAsJsonAsync("/courses", body).AssertStatusAsync(expected);
}
