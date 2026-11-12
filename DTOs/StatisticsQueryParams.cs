using System.ComponentModel.DataAnnotations;
using StudyTracker.API.Validation;

namespace StudyTracker.API.DTOs;

public sealed class StatisticsQueryParams
{
    [Required, StringLength(100), IanaTimeZone]
    public string TimeZoneId { get; set; } = "UTC";
}
