using System.Diagnostics;
namespace StudyTracker.API.Middleware;

public static class ApiErrors
{
    public static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;

    public static void Customize(ProblemDetailsContext context)
    {
        context.ProblemDetails.Instance ??= (context.HttpContext.Request.PathBase + context.HttpContext.Request.Path).ToString();
        context.ProblemDetails.Extensions["traceId"] = TraceId(context.HttpContext);
        if (!context.HttpContext.Response.HasStarted)
            context.HttpContext.Response.Headers.CacheControl = "no-store";
    }

    public static string Title(int status) => status switch
    {
        400 => "The request is invalid.",
        401 => "Authentication failed.",
        403 => "You do not have permission to do this.",
        404 => "Resource not found.",
        405 => "HTTP method not allowed.",
        409 => "The request conflicts with the current state.",
        413 => "The request body is too large.",
        415 => "Unsupported content type.",
        429 => "Too many requests.",
        503 => "The service is unavailable.",
        _ => status >= 500 ? "An unexpected error occurred." : "The request could not be completed."
    };

    public static IResult Problem(HttpContext context, int statusCode, string? title = null, string? detail = null)
    {
        // Results.Problem can bypass the customizer for unsupported Accept headers.
        // Set the guaranteed contract fields before invoking the framework writer.
        if (!context.Response.HasStarted) context.Response.Headers.CacheControl = "no-store";
        return Results.Problem(statusCode: statusCode, title: title ?? Title(statusCode), detail: detail,
            instance: (context.Request.PathBase + context.Request.Path).ToString(),
            extensions: new Dictionary<string, object?> { ["traceId"] = TraceId(context) });
    }

    public static Task WriteStatusAsync(HttpContext context) =>
        Problem(context, context.Response.StatusCode).ExecuteAsync(context);
}
