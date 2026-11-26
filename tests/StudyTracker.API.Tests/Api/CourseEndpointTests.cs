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

    [Fact]
    public async Task List_RejectsInvalidPage()
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.GetAsync("/courses?page=0").AssertStatusAsync(HttpStatusCode.BadRequest);
    }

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
