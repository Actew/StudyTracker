using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using StudyTracker.API.Middleware;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace StudyTracker.API.OpenApi;

public sealed class ApiResponseOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        var protectedEndpoint = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        // Security requirements describe the endpoint, not the entire document.
        operation.Security = new List<OpenApiSecurityRequirement>();
        if (protectedEndpoint)
        {
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                }] = Array.Empty<string>()
            });
            AddProblem("401", typeof(ProblemDetails));
            AddProblem("403", typeof(ProblemDetails));
        }
        AddProblem("500", typeof(ProblemDetails));
        if (context.ApiDescription.ParameterDescriptions.Any(p => p.Source.Id is "Body" or "Path" or "Query"))
            AddProblem("400", typeof(ValidationProblemDetails));
        if (context.ApiDescription.ParameterDescriptions.Any(p => p.Source.Id == "Body"))
        {
            AddProblem("413", typeof(ProblemDetails));
            AddProblem("415", typeof(ProblemDetails));
        }

        foreach (var response in operation.Responses)
        {
            if (!int.TryParse(response.Key, out var status) || status < 400) continue;
            response.Value.Description = ApiErrors.Title(status);
            response.Value.Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = new()
                {
                    Schema = context.SchemaGenerator.GenerateSchema(
                    status == 400 ? typeof(ValidationProblemDetails) : typeof(ProblemDetails), context.SchemaRepository)
                }
            };
            if (status == 401) response.Value.Headers["WWW-Authenticate"] = new OpenApiHeader
            { Description = "Bearer authentication challenge", Schema = new OpenApiSchema { Type = "string" } };
            if (status == 429) response.Value.Headers["Retry-After"] = new OpenApiHeader
            { Description = "Retry delay in seconds", Schema = new OpenApiSchema { Type = "integer", Minimum = 0 } };
        }

        void AddProblem(string status, Type type)
        {
            if (operation.Responses.ContainsKey(status)) return;
            operation.Responses[status] = new OpenApiResponse
            {
                Description = ApiErrors.Title(int.Parse(status)),
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/problem+json"] = new() { Schema = context.SchemaGenerator.GenerateSchema(type, context.SchemaRepository) }
                }
            };
        }
    }
}
