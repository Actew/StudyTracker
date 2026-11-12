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
        400 => "İstek doğrulanamadı.",
        401 => "Oturum doğrulanamadı.",
        403 => "Bu işlem için yetkiniz yok.",
        404 => "Kaynak bulunamadı.",
        405 => "HTTP metodu desteklenmiyor.",
        409 => "İşlem mevcut durumla çakışıyor.",
        413 => "İstek gövdesi çok büyük.",
        415 => "İçerik türü desteklenmiyor.",
        429 => "Çok fazla istek.",
        503 => "Hizmet şu anda kullanılamıyor.",
        _ => status >= 500 ? "Beklenmeyen bir hata oluştu." : "İstek tamamlanamadı."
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
