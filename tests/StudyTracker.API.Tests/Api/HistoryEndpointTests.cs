using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class HistoryEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private ApiClient _client = null!;

    public async ValueTask InitializeAsync() => _client = await api.CreateUserClientAsync();

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Changes_AreRecordedNewestFirst()
    {
        var categoryId = await _client.CreateCategoryAsync("Backend");
        await _client.Http.PutAsJsonAsync($"/api/Category/{categoryId}", new { categoryName = "Back end" })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        var studyId = await _client.CreateStudyAsync(categoryId, "EF Core");
        var sessionId = await _client.CreateSessionAsync(studyId, 25);
        await _client.Http.DeleteAsync($"/api/StudySession/{sessionId}").AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.PostAsync($"/api/StudySession/{sessionId}/restore", null).AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.PutAsJsonAsync($"/api/Study/{studyId}", new { title = "EF Core", categoryId, targetMinutes = 60, isCompleted = true })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.DeleteAsync($"/api/Study/{studyId}").AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.PostAsync($"/api/Study/{studyId}/restore", null).AssertStatusAsync(HttpStatusCode.NoContent);
        var spareId = await _client.CreateCategoryAsync("Spare");
        await _client.Http.DeleteAsync($"/api/Category/{spareId}").AssertStatusAsync(HttpStatusCode.NoContent);

        Assert.Equal(
        [
            "Category Deleted Spare",
            "Category Created Spare",
            "Study Restored EF Core",
            "Study Archived EF Core",
            "Study Completed EF Core",
            "Session Restored EF Core 25",
            "Session Deleted EF Core 25",
            "Session Logged EF Core 25",
            "Study Created EF Core",
            "Category Updated Back end",
            "Category Created Backend"
        ], await EntriesAsync("/api/History?pageSize=100"));
    }

    [Fact]
    public async Task UnchangedOrRejectedChanges_AreNotRecorded()
    {
        var categoryId = await _client.CreateCategoryAsync("Backend");
        var studyId = await _client.CreateStudyAsync(categoryId, "EF Core");

        await _client.Http.PutAsJsonAsync($"/api/Category/{categoryId}", new { categoryName = "Backend" })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.DeleteAsync($"/api/Category/{categoryId}").AssertStatusAsync(HttpStatusCode.Conflict);
        await _client.Http.DeleteAsync($"/api/Study/{studyId}").AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.DeleteAsync($"/api/Study/{studyId}").AssertStatusAsync(HttpStatusCode.NoContent);

        Assert.Equal(
            ["Study Archived EF Core", "Study Created EF Core", "Category Created Backend"],
            await EntriesAsync("/api/History"));
    }

    [Fact]
    public async Task List_FiltersBySubjectAndIsPaged()
    {
        var studyId = await _client.CreateStudyAsync(await _client.CreateCategoryAsync());
        for (var minutes = 1; minutes <= 3; minutes++)
            await _client.CreateSessionAsync(studyId, minutes);

        Assert.Equal(
            ["Session Logged Study 3", "Session Logged Study 2", "Session Logged Study 1"],
            await EntriesAsync("/api/History?subject=Session"));
        Assert.Equal(["Session Logged Study 1"], await EntriesAsync("/api/History?subject=session&page=3&pageSize=1"));
        await _client.Http.GetAsync("/api/History?subject=Unknown").AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    private async Task<string[]> EntriesAsync(string url) =>
        (await _client.Http.GetFromJsonAsync<JsonArray>(url))!
            .Select(e => $"{e!["subject"]} {e["action"]} {e["title"]}{(e["minutes"] is { } minutes ? $" {minutes}" : "")}")
            .ToArray();
}
