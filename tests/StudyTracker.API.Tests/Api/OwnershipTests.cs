using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class OwnershipTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private ApiClient _other = null!;
    private int _categoryId;
    private int _studyId;
    private int _sessionId;
    private int _trashedId;
    private int _archivedId;

    public async ValueTask InitializeAsync()
    {
        using var owner = await api.CreateUserClientAsync();
        _categoryId = await owner.CreateCategoryAsync();
        _studyId = await owner.CreateStudyAsync(_categoryId);
        _sessionId = await owner.CreateSessionAsync(_studyId, 25);
        _trashedId = await owner.CreateSessionAsync(_studyId, 5);
        await owner.Http.DeleteAsync($"/api/StudySession/{_trashedId}").AssertStatusAsync(HttpStatusCode.NoContent);
        _archivedId = await owner.CreateStudyAsync(_categoryId, "Archived");
        await owner.CreateSessionAsync(_archivedId, 10);
        await owner.Http.DeleteAsync($"/api/Study/{_archivedId}").AssertStatusAsync(HttpStatusCode.NoContent);

        _other = await api.CreateUserClientAsync();
    }

    public ValueTask DisposeAsync()
    {
        _other?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Lists_OnlyShowOwnData()
    {
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/api/Category"))!);
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/api/StudySession"))!);
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/api/StudySession/deleted"))!);
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/api/History"))!);
        Assert.Equal(0, (await _other.GetJsonAsync("/api/Study"))["totalCount"]!.GetValue<int>());
        Assert.Equal(0, (await _other.GetJsonAsync("/api/Study?isArchived=true"))["totalCount"]!.GetValue<int>());
        Assert.Equal(0, (await _other.GetJsonAsync("/api/Study/stats"))["totalFocusedMinutes"]!.GetValue<int>());
    }

    [Fact]
    public async Task OtherUsersResources_AreNotFound()
    {
        await _other.Http.GetAsync($"/api/Category/{_categoryId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.GetAsync($"/api/Study/{_studyId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.GetAsync($"/api/StudySession/{_sessionId}").AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OtherUsersResources_CannotBeChanged()
    {
        await _other.Http.PutAsJsonAsync($"/api/Category/{_categoryId}", new { categoryName = "Changed" })
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/api/Category/{_categoryId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PutAsJsonAsync($"/api/Study/{_studyId}", new { title = "Changed", categoryId = _categoryId, targetMinutes = 60 })
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/api/Study/{_studyId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PostAsync($"/api/Study/{_archivedId}/restore", null).AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/api/StudySession/{_sessionId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PostAsync($"/api/StudySession/{_trashedId}/restore", null).AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OtherUsersStudyAndCategory_CannotBeUsed()
    {
        await _other.Http.PostAsJsonAsync("/api/StudySession", new { studyId = _studyId, focusedMinutes = 25 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
        await _other.Http.PostAsJsonAsync("/api/Study", new { title = "Other", categoryId = _categoryId, targetMinutes = 60 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }
}
