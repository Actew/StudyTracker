using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
namespace StudyTracker.API.OpenApi;

public sealed class ProblemDetailsSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (!typeof(ProblemDetails).IsAssignableFrom(context.Type)) return;
        schema.Properties["traceId"] = new OpenApiSchema
        {
            Type = "string",
            Description = "Trace identifier that links the error to server logs."
        };
        schema.Required.Add("traceId");
    }
}
