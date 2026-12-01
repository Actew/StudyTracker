using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class StudyEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private ApiClient _client = null!;
    private int _categoryId;

    public async ValueTask InitializeAsync()
    {
        _client = await api.CreateUserClientAsync();
        _categoryId = await _client.CreateCategoryAsync();
    }

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Create_ReturnsDto()
    {
        using var response = await _client.Http.PostAsJsonAsync("/api/Study", new { title = "Study", categoryId = _categoryId, targetMinutes = 60 });

        await response.AssertStatusAsync(HttpStatusCode.Created);
        var study = await response.ReadJsonAsync();
        Assert.Equal(_categoryId, study["categoryId"]!.GetValue<int>());
        Assert.Equal(0, study["totalFocusedMinutes"]!.GetValue<int>());
        Assert.Null(study["category"]);
        await _client.Http.GetAsync(response.Headers.Location).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_ValidatesInput()
    {
        await PostStudyAsync(new { title = " ", categoryId = _categoryId, targetMinutes = 60 });
        await PostStudyAsync(new { title = new string('a', 101), categoryId = _categoryId, targetMinutes = 60 });
        await PostStudyAsync(new { title = "C#", categoryId = _categoryId, targetMinutes = 0 });
        await PostStudyAsync(new { title = "C#", categoryId = int.MaxValue, targetMinutes = 60 });
    }

    [Fact]
    public async Task CreateAndUpdate_RejectFocusedMinutes()
    {
        var id = await CreateStudyAsync("Study");

        await _client.Http.PostAsJsonAsync("/api/Study", new { title = "Study", categoryId = _categoryId, targetMinutes = 60, focusedMinutes = 99 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
        await _client.Http.PutAsJsonAsync($"/api/Study/{id}", new { title = "Study", categoryId = _categoryId, targetMinutes = 60, focusedMinutes = 999 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Total_FollowsSessions()
    {
        var id = await CreateStudyAsync("Study");
        var firstSession = await _client.CreateSessionAsync(id, 10);
        await _client.CreateSessionAsync(id, 5);

        Assert.Equal(15, await TotalAsync($"/api/Study/{id}"));
        var listed = (await _client.GetJsonAsync("/api/Study"))["items"]!.AsArray().Single(s => s!["id"]!.GetValue<int>() == id);
        Assert.Equal(15, listed!["totalFocusedMinutes"]!.GetValue<int>());

        await _client.Http.PutAsJsonAsync($"/api/Study/{id}", new { title = "Renamed", categoryId = _categoryId, targetMinutes = 90, isCompleted = false })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(15, await TotalAsync($"/api/Study/{id}"));

        await _client.Http.DeleteAsync($"/api/StudySession/{firstSession}").AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(5, await TotalAsync($"/api/Study/{id}"));
    }

    [Fact]
    public async Task Update_WithInvalidCategory_Returns400()
    {
        var id = await CreateStudyAsync("Original");

        using var response = await _client.Http.PutAsJsonAsync($"/api/Study/{id}", new { title = "Changed", categoryId = int.MaxValue, targetMinutes = 90 });

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.NotNull((await response.ReadJsonAsync())["errors"]?["CategoryId"]);
        Assert.Equal("Original", (await _client.GetJsonAsync($"/api/Study/{id}"))["title"]!.GetValue<string>());
    }

    [Fact]
    public async Task Update_MissingStudy_Returns404()
    {
        await _client.Http.PutAsJsonAsync($"/api/Study/{int.MaxValue}", new { title = "Missing", categoryId = int.MaxValue, targetMinutes = 90 })
            .AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ArchiveAndRestore_KeepHistory()
    {
        var categoryId = await _client.CreateCategoryAsync("Archive");
        var id = await CreateStudyAsync("Archived", categoryId: categoryId);
        var sessionId = await _client.CreateSessionAsync(id, 25);
        var statsBefore = await _client.GetJsonAsync("/api/Study/stats");

        await _client.Http.DeleteAsync($"/api/Study/{id}").AssertStatusAsync(HttpStatusCode.NoContent);

        await _client.Http.GetAsync($"/api/Study/{id}").AssertStatusAsync(HttpStatusCode.NotFound);
        var archived = await _client.GetJsonAsync($"/api/Study?isArchived=true&categoryId={categoryId}");
        Assert.Equal(id, archived["items"]!.AsArray().Single()!["id"]!.GetValue<int>());
        await _client.Http.PostAsJsonAsync("/api/StudySession", new { studyId = id, focusedMinutes = 10 })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
        await _client.Http.PutAsJsonAsync($"/api/Study/{id}", new { title = "Blocked", categoryId, targetMinutes = 60 })
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await _client.Http.GetAsync($"/api/StudySession/{sessionId}").AssertStatusAsync(HttpStatusCode.OK);
        Assert.True(JsonNode.DeepEquals(statsBefore, await _client.GetJsonAsync("/api/Study/stats")));

        await _client.Http.PostAsync($"/api/Study/{id}/restore", null).AssertStatusAsync(HttpStatusCode.NoContent);
        await _client.Http.PostAsync($"/api/Study/{id}/restore", null).AssertStatusAsync(HttpStatusCode.NoContent);

        Assert.Equal(25, await TotalAsync($"/api/Study/{id}"));
        await _client.CreateSessionAsync(id, 10);
        Assert.Equal(35, await TotalAsync($"/api/Study/{id}"));
    }

    [Fact]
    public async Task List_CombinesFiltersSortingAndPaging()
    {
        var categoryId = await _client.CreateCategoryAsync("Queries");
        var gamma = await CreateStudyAsync("QueryCase Gamma", 30, categoryId);
        var beta = await CreateStudyAsync("QueryCase Beta", 20, categoryId);
        var alpha = await CreateStudyAsync("QueryCase Alpha", 10, categoryId);
        var alphaTie = await CreateStudyAsync("QueryCase Alpha", 40, categoryId);
        var completed = await CreateStudyAsync("QueryCase Completed", 50, categoryId);
        await _client.Http.PutAsJsonAsync($"/api/Study/{completed}", new { title = "QueryCase Completed", categoryId, targetMinutes = 50, isCompleted = true })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        await CreateStudyAsync("QueryCase Other category", 60);
        var archived = await CreateStudyAsync("QueryCase Archived", 70, categoryId);
        await _client.Http.DeleteAsync($"/api/Study/{archived}").AssertStatusAsync(HttpStatusCode.NoContent);
        var query = $"/api/Study?categoryId={categoryId}&isCompleted=false&search=%20qUeRyCaSe%20&sortBy=title&pageSize=2";

        var pageOne = await _client.GetJsonAsync(query + "&sortDirection=asc&pageNumber=1");
        var pageTwo = await _client.GetJsonAsync(query + "&sortDirection=asc&pageNumber=2");
        var descendingOne = await _client.GetJsonAsync(query + "&sortDirection=desc&pageNumber=1");
        var descendingTwo = await _client.GetJsonAsync(query + "&sortDirection=desc&pageNumber=2");
        var byTarget = await _client.GetJsonAsync(query.Replace("sortBy=title", "sortBy=targetMinutes") + "&sortDirection=asc&pageNumber=2");
        var beyond = await _client.GetJsonAsync(query + "&pageNumber=3");
        var archivedPage = await _client.GetJsonAsync(query + "&isArchived=true&pageNumber=1");

        Assert.Equal(new[] { alpha, alphaTie }, Ids(pageOne));
        Assert.Equal(new[] { beta, gamma }, Ids(pageTwo));
        Assert.Equal(4, pageOne["totalCount"]!.GetValue<int>());
        Assert.Equal(2, pageOne["totalPages"]!.GetValue<int>());
        Assert.Equal(2, pageOne["pageSize"]!.GetValue<int>());
        Assert.Equal(2, pageTwo["pageNumber"]!.GetValue<int>());
        Assert.Equal(new[] { gamma, beta }, Ids(descendingOne));
        Assert.Equal(new[] { alpha, alphaTie }, Ids(descendingTwo));
        Assert.Equal(new[] { gamma, alphaTie }, Ids(byTarget));
        Assert.Empty(Ids(beyond));
        Assert.Equal(4, beyond["totalCount"]!.GetValue<int>());
        Assert.Equal(2, beyond["totalPages"]!.GetValue<int>());
        Assert.Equal(new[] { archived }, Ids(archivedPage));
    }

    private async Task<int> CreateStudyAsync(string title, int targetMinutes = 60, int? categoryId = null)
    {
        using var response = await _client.Http.PostAsJsonAsync("/api/Study",
            new { title, categoryId = categoryId ?? _categoryId, targetMinutes });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return await response.ReadIdAsync();
    }

    private Task PostStudyAsync(object body) =>
        _client.Http.PostAsJsonAsync("/api/Study", body).AssertStatusAsync(HttpStatusCode.BadRequest);

    private async Task<int> TotalAsync(string url) =>
        (await _client.GetJsonAsync(url))["totalFocusedMinutes"]!.GetValue<int>();

    private static int[] Ids(JsonNode page) =>
        page["items"]!.AsArray().Select(item => item!["id"]!.GetValue<int>()).ToArray();
}
