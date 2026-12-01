using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class OwnershipTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private ApiClient _other = null!;
    private int _categoryId;
    private int _courseId;
    private int _sessionId;
    private int _archivedId;

    public async ValueTask InitializeAsync()
    {
        using var owner = await api.CreateUserClientAsync();
        _categoryId = await owner.CreateCategoryAsync();
        _courseId = await owner.CreateCourseAsync(_categoryId);
        _sessionId = await owner.CreateSessionAsync(_courseId, 25);
        _archivedId = await owner.CreateCourseAsync(_categoryId, "Archived");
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
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/courses"))!);
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/api/Category"))!);
        Assert.Empty((await _other.Http.GetFromJsonAsync<JsonArray>("/study-sessions"))!);
        Assert.Equal(0, (await _other.GetJsonAsync("/api/Study"))["totalCount"]!.GetValue<int>());
        Assert.Equal(0, (await _other.GetJsonAsync("/api/Study?isArchived=true"))["totalCount"]!.GetValue<int>());
        Assert.Equal(0, (await _other.GetJsonAsync("/api/Study/stats"))["totalFocusedMinutes"]!.GetValue<int>());
    }

    [Fact]
    public async Task OtherUsersResources_AreNotFound()
    {
        await _other.Http.GetAsync($"/api/Category/{_categoryId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.GetAsync($"/courses/{_courseId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.GetAsync($"/api/Study/{_courseId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.GetAsync($"/study-sessions/{_sessionId}").AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OtherUsersResources_CannotBeChanged()
    {
        await _other.Http.PutAsJsonAsync($"/api/Category/{_categoryId}", new { categoryName = "Changed" })
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/api/Category/{_categoryId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PutAsJsonAsync($"/api/Study/{_courseId}", new { title = "Changed", categoryId = _categoryId, targetMinutes = 60 })
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/api/Study/{_courseId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PostAsync($"/api/Study/{_archivedId}/restore", null).AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/api/StudySession/{_sessionId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PutAsJsonAsync($"/courses/{_courseId}", new { title = "Changed", categoryId = _categoryId, targetMinutes = 60 })
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/courses/{_courseId}").AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.PostAsync($"/courses/{_archivedId}/restore", null).AssertStatusAsync(HttpStatusCode.NotFound);
        await _other.Http.DeleteAsync($"/study-sessions/{_sessionId}").AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OtherUsersCourseAndCategory_CannotBeUsed()
    {
        await _other.Http.PostAsJsonAsync("/study-sessions", new { courseId = _courseId, focusedMinutes = 25 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
        await _other.Http.PostAsJsonAsync("/courses", new { title = "Other", categoryId = _categoryId })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }
}
