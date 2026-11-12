using System.ComponentModel.DataAnnotations;
using StudyTracker.API.Services;

namespace StudyTracker.API.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class IanaTimeZoneAttribute : ValidationAttribute
{
    public IanaTimeZoneAttribute() => ErrorMessage = "Geçerli bir IANA saat dilimi girin (ör. Europe/Istanbul veya UTC).";

    public override bool IsValid(object? value) => value is null ||
        (value is string id && ReportingCalendar.TryGetTimeZone(id, out _));
}
