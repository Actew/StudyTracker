namespace StudyTracker.API.DTOs;

public class DateRangeStatsDto
{
    public int TotalSessions { get; set; }

    public int TotalFocusedMinutes { get; set; }

    public int TotalStudies { get; set; }

    public double FocusRate { get; set; }

    public int TotalTargetMinutes { get; set; }

    public string TimeZoneId { get; set; } = "UTC";

    public DateTime PeriodStartUtc { get; set; }

    public DateTime PeriodEndUtcExclusive { get; set; }
}
