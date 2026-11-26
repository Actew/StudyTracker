using System.Net;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class StatisticsEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly string[] Fields =
    [
        "totalSessions", "totalFocusedMinutes", "totalStudies", "focusRate", "totalTargetMinutes",
        "timeZoneId", "periodStartUtc", "periodEndUtcExclusive"
    ];

    [Theory]
    [InlineData("today")]
    [InlineData("week")]
    public async Task Stats_DefaultToUtc(string period)
    {
        using var client = await api.CreateUserClientAsync();

        var stats = (await client.GetJsonAsync($"/api/Study/stats/{period}")).AsObject();

        Assert.Equal("UTC", stats["timeZoneId"]!.GetValue<string>());
        Assert.Equal(Fields.Order(), stats.Select(p => p.Key).Order());
    }

    [Theory]
    [InlineData("today")]
    [InlineData("week")]
    public async Task Stats_UseRequestedTimeZone(string period)
    {
        using var client = await api.CreateUserClientAsync();

        var stats = await client.GetJsonAsync($"/api/Study/stats/{period}?timeZoneId=Europe%2FIstanbul");

        Assert.Equal("Europe/Istanbul", stats["timeZoneId"]!.GetValue<string>());
        Assert.EndsWith("Z", stats["periodStartUtc"]!.GetValue<string>());
        Assert.EndsWith("Z", stats["periodEndUtcExclusive"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("today", "Invalid%2FZone")]
    [InlineData("today", "")]
    [InlineData("today", "Turkey%20Standard%20Time")]
    [InlineData("week", "Invalid%2FZone")]
    [InlineData("week", "")]
    [InlineData("week", "Turkey%20Standard%20Time")]
    public async Task Stats_RejectInvalidTimeZone(string period, string zone)
    {
        using var client = await api.CreateUserClientAsync();

        using var response = await client.Http.GetAsync($"/api/Study/stats/{period}?timeZoneId={zone}");

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.NotNull((await response.ReadJsonAsync())["errors"]?["TimeZoneId"]);
    }
}
