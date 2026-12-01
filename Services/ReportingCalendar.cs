namespace StudyTracker.API.Services;

public enum ReportingPeriod { Day, Week }
public sealed record ReportingWindow(DateTime StartUtc, DateTime EndUtcExclusive, string TimeZoneId);

public static class ReportingCalendar
{
    public static bool TryGetTimeZone(string? id, out TimeZoneInfo zone)
    {
        zone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id)) return false;
        if (string.Equals(id, "UTC", StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            var candidate = TimeZoneInfo.FindSystemTimeZoneById(id);
            if (!candidate.HasIanaId) return false;
            zone = candidate;
            return true;
        }
        catch (TimeZoneNotFoundException) { return false; }
        catch (InvalidTimeZoneException) { return false; }
    }

    public static ReportingWindow Current(DateTimeOffset now, string id, ReportingPeriod period)
    {
        if (!TryGetTimeZone(id, out var zone)) throw new ArgumentException("Use a valid IANA time zone.", nameof(id));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var start = period switch
        {
            ReportingPeriod.Day => today,
            ReportingPeriod.Week => today.AddDays(-(((int)today.DayOfWeek + 6) % 7)),
            _ => throw new ArgumentOutOfRangeException(nameof(period))
        };
        var end = start.AddDays(period == ReportingPeriod.Day ? 1 : 7);
        return ForDates(start, end, zone);
    }

    public static ReportingWindow ForDates(DateOnly start, DateOnly endExclusive, TimeZoneInfo zone)
    {
        if (start > endExclusive) throw new ArgumentException("The start date cannot be after the end date.");
        return new ReportingWindow(BoundaryUtc(start, zone), BoundaryUtc(endExclusive, zone), zone.Id);
    }

    private static DateTime BoundaryUtc(DateOnly date, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // Some zones advance clocks at midnight. Start at the first valid local instant.
        for (var minutes = 0; zone.IsInvalidTime(local); minutes++)
        {
            if (minutes >= 2880) throw new ArgumentException("Could not resolve the time zone boundary.");
            local = local.AddMinutes(1);
        }
        // Repeated midnight: the earlier UTC occurrence includes the complete local day.
        if (zone.IsAmbiguousTime(local))
            return new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime;
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
