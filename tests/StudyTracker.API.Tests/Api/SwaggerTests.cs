using System.Net;
using System.Text.Json.Nodes;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class SwaggerTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        using var client = api.CreateApiClient();

        await client.Http.GetAsync("/health").AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SwaggerUi_IsNotCached()
    {
        using var client = api.CreateApiClient();

        using var page = await client.Http.GetAsync("/swagger/index.html");
        using var config = await client.Http.GetAsync("/swagger/index.js");
        using var csrf = await client.Http.GetAsync("/swagger/csrf.js");

        var html = await page.Content.ReadAsStringAsync();
        Assert.True(page.Headers.CacheControl?.NoStore);
        Assert.Contains("index.js?v=", html);
        Assert.Contains("/swagger/csrf.js?v=", html);
        Assert.True(config.Headers.CacheControl?.NoStore);
        Assert.Contains("window.studyTrackerCsrf(request)", await config.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, csrf.StatusCode);
        Assert.True(csrf.Headers.CacheControl?.NoStore);
        Assert.Contains("X-CSRF-TOKEN", await csrf.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Spec_DescribesEndpointsAndSecurity()
    {
        var paths = (await GetSpecAsync())["paths"]!;

        Assert.NotNull(paths["/api/Study"]!["post"]);
        Assert.NotNull(paths["/api/StudySession"]!["get"]);
        Assert.NotEmpty(paths["/api/Study"]!["get"]!["security"]!.AsArray());
        Assert.Equal(0, paths["/api/Auth/login"]!["post"]!["security"]?.AsArray().Count ?? 0);
        Assert.Equal(0, paths["/health"]!["get"]!["security"]?.AsArray().Count ?? 0);
        Assert.NotNull(paths["/api/Auth/csrf"]!["get"]!["responses"]!["200"]);
        Assert.NotNull(paths["/api/Study"]!["post"]!["responses"]!["201"]);
    }

    [Fact]
    public async Task Spec_UsesProblemDetailsForErrors()
    {
        var spec = await GetSpecAsync();

        var errors = spec["paths"]!.AsObject()
            .SelectMany(path => path.Value!.AsObject())
            .Select(operation => operation.Value?["responses"])
            .OfType<JsonObject>()
            .SelectMany(responses => responses)
            .Where(response => int.TryParse(response.Key, out var code) && code >= 400)
            .ToList();

        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.NotNull(e.Value?["content"]?["application/problem+json"]?["schema"]));
        Assert.NotNull(spec["components"]!["schemas"]!["ProblemDetails"]!["properties"]!["traceId"]);
        Assert.NotNull(spec["paths"]!["/api/Auth/login"]!["post"]!["responses"]!["429"]!["headers"]!["Retry-After"]);
    }

    [Theory]
    [InlineData("today")]
    [InlineData("week")]
    public async Task Spec_DescribesStatistics(string period)
    {
        var operation = (await GetSpecAsync())["paths"]![$"/api/Study/stats/{period}"]!["get"]!;

        var schema = operation["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>();
        var zone = operation["parameters"]!.AsArray()
            .Single(p => string.Equals(p!["name"]!.GetValue<string>(), "TimeZoneId", StringComparison.OrdinalIgnoreCase))!;
        Assert.EndsWith("/DateRangeStatsDto", schema);
        Assert.NotEqual(true, zone["required"]?.GetValue<bool>());
        Assert.Equal("UTC", zone["schema"]!["default"]!.GetValue<string>());
    }

    private async Task<JsonNode> GetSpecAsync()
    {
        using var client = api.CreateApiClient();
        return await client.GetJsonAsync("/swagger/v1/swagger.json");
    }
}
