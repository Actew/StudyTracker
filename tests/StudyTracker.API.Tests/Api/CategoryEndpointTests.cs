using System.Net;
using System.Net.Http.Json;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class CategoryEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    public static TheoryData<string?> InvalidNames => new() { (string?)null, "", "   ", new string('x', 51) };

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public async Task Create_RejectsInvalidName(string? name)
    {
        using var client = await api.CreateUserClientAsync();

        using var response = await client.Http.PostAsJsonAsync("/api/Category", new { categoryName = name });

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.NotNull((await response.ReadJsonAsync())["errors"]?["CategoryName"]);
    }

    [Fact]
    public async Task Create_RejectsLongDescription()
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.PostAsJsonAsync("/api/Category", new { categoryName = "Test", categoryDescription = new string('x', 201) })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_AcceptsMaxLengths()
    {
        using var client = await api.CreateUserClientAsync();

        using var response = await client.Http.PostAsJsonAsync("/api/Category",
            new { categoryName = new string('N', 50), categoryDescription = new string('D', 200) });

        await response.AssertStatusAsync(HttpStatusCode.Created);
        var body = (await response.ReadJsonAsync()).AsObject();
        Assert.Equal(3, body.Count);
        Assert.False(body.ContainsKey("user"));
        await client.Http.GetAsync(response.Headers.Location).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_TrimsNameAndDefaultsDescription()
    {
        using var client = await api.CreateUserClientAsync();

        using var response = await client.Http.PostAsJsonAsync("/api/Category", new { categoryName = "  Optional  " });

        var body = await response.ReadJsonAsync();
        Assert.Equal("Optional", body["categoryName"]!.GetValue<string>());
        Assert.Equal("", body["categoryDescription"]!.GetValue<string>());
    }

    [Fact]
    public async Task Update_ValidatesInput()
    {
        using var client = await api.CreateUserClientAsync();
        var id = await client.CreateCategoryAsync();

        await client.Http.PutAsJsonAsync($"/api/Category/{id}", new { categoryName = "   " })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
        await client.Http.PutAsJsonAsync($"/api/Category/{id}", new { categoryName = "Test", categoryDescription = new string('x', 201) })
            .AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_TrimsValues()
    {
        using var client = await api.CreateUserClientAsync();
        var id = await client.CreateCategoryAsync();

        await client.Http.PutAsJsonAsync($"/api/Category/{id}", new { categoryName = "  Renamed  ", categoryDescription = (string?)null })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        var renamed = await client.GetJsonAsync($"/api/Category/{id}");
        await client.Http.PutAsJsonAsync($"/api/Category/{id}", new { categoryName = "Renamed", categoryDescription = "  Notes  " })
            .AssertStatusAsync(HttpStatusCode.NoContent);
        var described = await client.GetJsonAsync($"/api/Category/{id}");

        Assert.Equal("Renamed", renamed["categoryName"]!.GetValue<string>());
        Assert.Equal("", renamed["categoryDescription"]!.GetValue<string>());
        Assert.Equal("Notes", described["categoryDescription"]!.GetValue<string>());
    }

    [Fact]
    public async Task Delete_RemovesUnusedCategory()
    {
        using var client = await api.CreateUserClientAsync();
        var id = await client.CreateCategoryAsync();

        await client.Http.DeleteAsync($"/api/Category/{id}").AssertStatusAsync(HttpStatusCode.NoContent);

        await client.Http.DeleteAsync($"/api/Category/{id}").AssertStatusAsync(HttpStatusCode.NotFound);
        await client.Http.GetAsync($"/api/Category/{id}").AssertStatusAsync(HttpStatusCode.NotFound);
        await client.Http.PutAsJsonAsync($"/api/Category/{id}", new { categoryName = "Missing" })
            .AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_RejectsNonPositiveId()
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.GetAsync("/api/Category/0").AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_WithStudies_ReturnsConflict(bool archived)
    {
        using var client = await api.CreateUserClientAsync();
        var id = await client.CreateCategoryAsync();
        var courseId = await client.CreateCourseAsync(id);
        if (archived)
            await client.Http.DeleteAsync($"/api/Study/{courseId}").AssertStatusAsync(HttpStatusCode.NoContent);

        await client.Http.DeleteAsync($"/api/Category/{id}").AssertStatusAsync(HttpStatusCode.Conflict);
    }
}
