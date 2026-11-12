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
            Description = "Hata cevabını sunucu loglarıyla eşleştiren takip kimliği."
        };
        schema.Required.Add("traceId");
    }
}
