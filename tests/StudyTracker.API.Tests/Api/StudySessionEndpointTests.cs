using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class StudySessionEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private ApiClient _client = null!;
    private int _studyId;

    public async ValueTask InitializeAsync()
    {
        _client = await api.CreateUserClientAsync();
        _studyId = await _client.CreateStudyAsync(await _client.CreateCategoryAsync());
    }

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public async Task Create_RejectsInvalidDuration(int minutes)
    {
        await _client.Http.PostAsJsonAsync("/api/StudySession", new { studyId = _studyId, focusedMinutes = minutes })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_RejectsMissingStudy()
    {
        await _client.Http.PostAsJsonAsync("/api/StudySession", new { studyId = int.MaxValue, focusedMinutes = 25 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_AddsToStudyTotal()
    {
        using var response = await _client.Http.PostAsJsonAsync("/api/StudySession", new { studyId = _studyId, focusedMinutes = 25 });

        await response.AssertStatusAsync(HttpStatusCode.Created);
        await _client.Http.GetAsync(response.Headers.Location).AssertStatusAsync(HttpStatusCode.OK);
        var session = Assert.Single((await _client.Http.GetFromJsonAsync<JsonArray>("/api/StudySession"))!);
        Assert.Equal(_studyId, session!["studyId"]!.GetValue<int>());
        Assert.Equal(25, (await _client.GetJsonAsync($"/api/Study/{_studyId}"))["totalFocusedMinutes"]!.GetValue<int>());
    }

    [Fact]
    public async Task List_IsPaged()
    {
        var deleted = await _client.CreateSessionAsync(_studyId, 1);
        await _client.Http.DeleteAsync($"/api/StudySession/{deleted}").AssertStatusAsync(HttpStatusCode.NoContent);
        for (var i = 0; i < 22; i++)
            await _client.CreateSessionAsync(_studyId, 1);

        var firstPage = await SessionIdsAsync("/api/StudySession");
        var pageOne = await SessionIdsAsync("/api/StudySession?page=1&pageSize=10");
        var pageTwo = await SessionIdsAsync("/api/StudySession?page=2&pageSize=10");
        var pageThree = await SessionIdsAsync("/api/StudySession?page=3&pageSize=10");

        Assert.Equal(20, firstPage.Length);
        Assert.Equal(firstPage.Take(10), pageOne);
        Assert.Equal(10, pageTwo.Length);
        Assert.Empty(pageOne.Intersect(pageTwo));
        Assert.Equal(2, pageThree.Length);
        Assert.DoesNotContain(deleted, firstPage);
    }

    [Fact]
    public async Task Delete_MovesSessionToTrash()
    {
        var id = await _client.CreateSessionAsync(_studyId, 25);

        await _client.Http.DeleteAsync($"/api/StudySession/{id}").AssertStatusAsync(HttpStatusCode.NoContent);

        await _client.Http.GetAsync($"/api/StudySession/{id}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _client.Http.DeleteAsync($"/api/StudySession/{id}").AssertStatusAsync(HttpStatusCode.NotFound);
        Assert.Empty(await SessionIdsAsync("/api/StudySession"));
        Assert.Equal(0, (await _client.GetJsonAsync($"/api/Study/{_studyId}"))["totalFocusedMinutes"]!.GetValue<int>());
        Assert.Equal(0, (await _client.GetJsonAsync("/api/Study/stats"))["totalFocusedMinutes"]!.GetValue<int>());

        var trashed = Assert.Single((await _client.Http.GetFromJsonAsync<JsonArray>("/api/StudySession/deleted"))!);
        Assert.Equal(id, trashed!["id"]!.GetValue<int>());
        Assert.Equal(25, trashed["focusedMinutes"]!.GetValue<int>());
        Assert.NotNull(trashed["deletedAt"]);
    }

    [Fact]
    public async Task Restore_BringsSessionBack()
    {
        var id = await _client.CreateSessionAsync(_studyId, 25);
        await _client.Http.DeleteAsync($"/api/StudySession/{id}").AssertStatusAsync(HttpStatusCode.NoContent);

        await _client.Http.PostAsync($"/api/StudySession/{id}/restore", null).AssertStatusAsync(HttpStatusCode.NoContent);

        await _client.Http.GetAsync($"/api/StudySession/{id}").AssertStatusAsync(HttpStatusCode.OK);
        Assert.Empty(await SessionIdsAsync("/api/StudySession/deleted"));
        Assert.Equal(25, (await _client.GetJsonAsync($"/api/Study/{_studyId}"))["totalFocusedMinutes"]!.GetValue<int>());
    }

    [Fact]
    public async Task Restore_RejectsUnknownSession()
    {
        await _client.Http.PostAsync($"/api/StudySession/{int.MaxValue}/restore", null)
            .AssertStatusAsync(HttpStatusCode.NotFound);
    }

    private async Task<int[]> SessionIdsAsync(string url) =>
        (await _client.Http.GetFromJsonAsync<JsonArray>(url))!.Select(s => s!["id"]!.GetValue<int>()).ToArray();
}
