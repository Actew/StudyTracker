using System.Net;
using System.Text;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class ErrorResponseTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/courses/2147483647")]
    [InlineData("/study-sessions/2147483647")]
    [InlineData("/api/Study/2147483647")]
    [InlineData("/api/StudySession/2147483647")]
    [InlineData("/does-not-exist")]
    public async Task MissingResource_Returns404(string path)
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.GetAsync(path).AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UnsupportedMethod_Returns405()
    {
        using var client = await api.CreateUserClientAsync();

        await client.Http.PutAsync("/courses", null).AssertStatusAsync(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task UnsupportedContentType_Returns415()
    {
        using var client = await api.CreateUserClientAsync();
        using var content = new StringContent("body", Encoding.UTF8, "text/plain");

        await client.Http.PostAsync("/courses", content).AssertStatusAsync(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task MalformedJson_Returns400WithErrors()
    {
        using var client = await api.CreateUserClientAsync();
        using var content = new StringContent("{", Encoding.UTF8, "application/json");

        using var response = await client.Http.PostAsync("/courses", content);

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.NotEmpty((await response.ReadJsonAsync())["errors"]!.AsObject());
    }
}
