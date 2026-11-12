namespace StudyTracker.API.Middleware;

public sealed class GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client is gone; do not try to send JSON or report a server error.
            logger.LogInformation("Request cancelled. Path: {Path}, TraceId: {TraceId}",
                context.Request.Path, ApiErrors.TraceId(context));
            if (!context.Response.HasStarted) context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                logger.LogError(exception, "Response already started. Path: {Path}, TraceId: {TraceId}",
                    context.Request.Path, ApiErrors.TraceId(context));
                throw;
            }

            var status = exception switch
            {
                BadHttpRequestException badRequest => badRequest.StatusCode,
                UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
                KeyNotFoundException => StatusCodes.Status404NotFound,
                ArgumentException when exception is not ArgumentNullException => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status500InternalServerError
            };
            if (status < 500)
                logger.LogWarning("Request rejected. Status: {Status}, Type: {Type}, Path: {Path}, TraceId: {TraceId}",
                    status, exception.GetType().Name, context.Request.Path, ApiErrors.TraceId(context));
            else
                logger.LogError(exception, "Unhandled request error. Path: {Path}, TraceId: {TraceId}",
                    context.Request.Path, ApiErrors.TraceId(context));

            context.Response.Clear();
            if (status == 401) context.Response.Headers.WWWAuthenticate = "Bearer";
            await ApiErrors.Problem(context, status, title: ApiErrors.Title(status),
                detail: status >= 500 ? "Lütfen daha sonra tekrar deneyin." : null).ExecuteAsync(context);
        }
    }
}
