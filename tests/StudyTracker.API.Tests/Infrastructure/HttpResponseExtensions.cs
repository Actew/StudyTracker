using System.Net;
using System.Text.Json.Nodes;

namespace StudyTracker.API.Tests.Infrastructure;

public static class HttpResponseExtensions
{
    public static async Task AssertStatusAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        if ((int)expected < 400)
            return;

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync();
        Assert.Equal((int)expected, problem["status"]!.GetValue<int>());
        Assert.NotNull(problem["title"]);
        Assert.NotNull(problem["instance"]);
        Assert.NotNull(problem["traceId"]);
        Assert.Null(problem["statusCode"]);
        Assert.Null(problem["message"]);
    }

    public static async Task AssertStatusAsync(this Task<HttpResponseMessage> request, HttpStatusCode expected)
    {
        using var response = await request;
        await response.AssertStatusAsync(expected);
    }

    public static async Task<JsonNode> ReadJsonAsync(this HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

    public static async Task<int> ReadIdAsync(this HttpResponseMessage response) =>
        (await response.ReadJsonAsync())["id"]!.GetValue<int>();
}
