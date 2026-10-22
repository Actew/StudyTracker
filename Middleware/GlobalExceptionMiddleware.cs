namespace StudyTracker.API.Middleware
{
    public class GlobalExceptionMiddleware
    {

        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;


        public GlobalExceptionMiddleware(RequestDelegate next,
            ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;

        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {

                if (ex is ArgumentException
                    || ex is KeyNotFoundException
                    || ex is UnauthorizedAccessException)
                {

                    _logger.LogError(
                        ex,
                        "İstek işlenirken hata oluştu. Path: {Path}",
                        context.Request.Path);
                }

                else
                {
                    _logger.LogError(
                        ex,
                       "İstek işlenirken beklenmeyen bir hata oluştu. Path: {Path}",
                        context.Request.Path);
                }

                await HandleExceptionAsync(context, ex);
            }
        }

        public static async Task HandleExceptionAsync(
            HttpContext context,
            Exception exception)

        {
            context.Response.ContentType = "appilication/json";

            context.Response.StatusCode = exception switch
            {
                UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
                KeyNotFoundException => StatusCodes.Status404NotFound,
                ArgumentException => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status500InternalServerError
            };

            var response = new
            {
                statusCode = context.Response.StatusCode,

                message = context.Response.StatusCode == StatusCodes.Status500InternalServerError
                    ? "Beklenmeyen bir hata oluştu."
                    : exception.Message
            };

            await context.Response.WriteAsJsonAsync(response);
        }

    }
}
