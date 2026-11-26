using System.Globalization;
using StudyTracker.API.Services;

namespace StudyTracker.API.Tests.Services;

public sealed class ReportingCalendarTests
{
    [Theory]
    [InlineData("2026-11-12T22:30:00Z", "Europe/Istanbul", ReportingPeriod.Day, "2026-11-12T21:00:00Z", "2026-11-13T21:00:00Z")]
    [InlineData("2026-11-15T20:59:59Z", "Europe/Istanbul", ReportingPeriod.Week, "2026-11-08T21:00:00Z", "2026-11-15T21:00:00Z")]
    [InlineData("2026-11-15T21:00:00Z", "Europe/Istanbul", ReportingPeriod.Week, "2026-11-15T21:00:00Z", "2026-11-22T21:00:00Z")]
    [InlineData("2027-01-01T12:00:00Z", "Europe/Istanbul", ReportingPeriod.Week, "2026-12-27T21:00:00Z", "2027-01-03T21:00:00Z")]
    [InlineData("2026-03-08T12:00:00Z", "America/New_York", ReportingPeriod.Day, "2026-03-08T05:00:00Z", "2026-03-09T04:00:00Z")]
    [InlineData("2026-11-01T12:00:00Z", "America/New_York", ReportingPeriod.Day, "2026-11-01T04:00:00Z", "2026-11-02T05:00:00Z")]
    [InlineData("2018-11-04T12:00:00Z", "America/Sao_Paulo", ReportingPeriod.Day, "2018-11-04T03:00:00Z", "2018-11-05T02:00:00Z")]
    // Cuba changed its future DST rules in October 2026, so use a past transition.
    [InlineData("2025-11-02T12:00:00Z", "America/Havana", ReportingPeriod.Day, "2025-11-02T04:00:00Z", "2025-11-03T05:00:00Z")]
    public void Current_UsesLocalCalendar(string now, string zone, ReportingPeriod period, string start, string end)
    {
        var window = ReportingCalendar.Current(Instant(now), zone, period);

        Assert.Equal(Instant(start).UtcDateTime, window.StartUtc);
        Assert.Equal(Instant(end).UtcDateTime, window.EndUtcExclusive);
        Assert.Equal(DateTimeKind.Utc, window.StartUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, window.EndUtcExclusive.Kind);
    }

    [Theory]
    [InlineData("2026-03-08T12:00:00Z", 167)]
    [InlineData("2026-11-01T12:00:00Z", 169)]
    public void Current_WeekLengthFollowsDst(string now, int hours)
    {
        var week = ReportingCalendar.Current(Instant(now), "America/New_York", ReportingPeriod.Week);

        Assert.Equal(hours, (week.EndUtcExclusive - week.StartUtc).TotalHours);
    }

    [Theory]
    [InlineData("Invalid/Zone")]
    [InlineData("Turkey Standard Time")]
    public void TryGetTimeZone_RejectsUnknownAndWindowsIds(string zone)
    {
        Assert.False(ReportingCalendar.TryGetTimeZone(zone, out _));
    }

    private static DateTimeOffset Instant(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
}
