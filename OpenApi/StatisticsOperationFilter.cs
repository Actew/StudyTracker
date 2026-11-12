using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using StudyTracker.API.DTOs;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace StudyTracker.API.OpenApi;

public sealed class StatisticsOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (!context.MethodInfo.GetParameters().Any(p => p.ParameterType == typeof(StatisticsQueryParams)))
            return;

        var zone = operation.Parameters.FirstOrDefault(p =>
            string.Equals(p.Name, nameof(StatisticsQueryParams.TimeZoneId), StringComparison.OrdinalIgnoreCase));
        if (zone is null) return;

        // An omitted query retains the DTO's UTC default; an explicitly blank value is invalid.
        zone.Required = false;
        zone.Description = "IANA time zone for calendar boundaries, e.g. Europe/Istanbul. Defaults to UTC. Weeks start Monday. Archives remain in reports.";
        zone.Schema.Default = new OpenApiString("UTC");
        zone.Example = new OpenApiString("Europe/Istanbul");
    }
}
