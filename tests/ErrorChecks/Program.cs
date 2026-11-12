using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.Features;
using StudyTracker.API.Middleware;

var capture = new CaptureLogs();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Logging.ClearProviders(); builder.Logging.AddProvider(capture);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiErrors.Customize);
await using var app = builder.Build();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseStatusCodePages(context => ApiErrors.WriteStatusAsync(context.HttpContext));
app.MapGet("/argument", () => Task.FromException<IResult>(new ArgumentException("private-marker")));
app.MapGet("/missing", () => Task.FromException<IResult>(new KeyNotFoundException("private-marker")));
app.MapGet("/unauthorized", () => Task.FromException<IResult>(new UnauthorizedAccessException("private-marker")));
app.MapGet("/unexpected", () => Task.FromException<IResult>(new InvalidOperationException("private-marker")));
app.MapGet("/null-argument", () => Task.FromException<IResult>(new ArgumentNullException("private-marker")));
app.MapGet("/large", () => Task.FromException<IResult>(new BadHttpRequestException("private-marker", 413)));
app.MapGet("/timeout", () => Task.FromException<IResult>(new OperationCanceledException("private-marker")));
app.MapGet("/forbidden", () => Results.StatusCode(403));
app.MapGet("/unavailable", () => Results.StatusCode(503));
app.MapGet("/ok", () => Results.Ok(new { value = "unchanged" }));
app.MapPost("/empty", () => Results.NoContent());
app.MapPost("/body", (Body dto) => Results.Ok(dto));
app.MapGet("/conflict", () => Results.Problem(statusCode: 409, title: "Already formatted"));
await app.StartAsync();
using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10) };
var checks = 0;
try
{
    foreach (var (path, status, level) in new[]{("/argument",400,LogLevel.Warning),("/missing",404,LogLevel.Warning),
        ("/unauthorized",401,LogLevel.Warning),("/large",413,LogLevel.Warning),("/unexpected",500,LogLevel.Error),
        ("/null-argument",500,LogLevel.Error),("/timeout",500,LogLevel.Error)})
    {
        using var response = await client.GetAsync(path);
        await Problem(response, status, path);
        Check(capture.Entries.Any(e => e.Level == level && e.Message.Contains($"Path: {path},")), "Expected log level for " + path);
    }
    foreach (var (path, status) in new[] { ("/does-not-exist", 404), ("/forbidden", 403), ("/unavailable", 503) })
        await Problem(await client.GetAsync(path), status, path);
    using (var wrongMethod = await client.PutAsync("/ok", null))
    {
        await Problem(wrongMethod, 405, "/ok");
        Check(wrongMethod.Content.Headers.Allow.Contains("GET"), "405 preserves Allow header");
    }
    using (var content = new StringContent("not-json", System.Text.Encoding.UTF8, "text/plain"))
        await Problem(await client.PostAsync("/body", content), 415, "/body");
    using (var request = new HttpRequestMessage(HttpMethod.Get, "/does-not-exist"))
    {
        request.Headers.Accept.ParseAdd("text/plain");
        await Problem(await client.SendAsync(request), 404, "/does-not-exist");
    }
    using (var success = await client.GetAsync("/ok"))
        Check(success.StatusCode == HttpStatusCode.OK && (await success.Content.ReadFromJsonAsync<JsonNode>())!["value"]!.GetValue<string>() == "unchanged", "Success response not wrapped");
    using (var empty = await client.PostAsync("/empty", null))
        Check(empty.StatusCode == HttpStatusCode.NoContent && (await empty.Content.ReadAsByteArrayAsync()).Length == 0, "204 remains empty");
    using (var conflict = await client.GetAsync("/conflict"))
        Check((await conflict.Content.ReadFromJsonAsync<JsonNode>())!["title"]!.GetValue<string>() == "Already formatted", "Existing ProblemDetails not wrapped again");

    var cancelled = new DefaultHttpContext { RequestServices = app.Services, RequestAborted = new CancellationToken(true) };
    cancelled.Request.Path = "/cancelled"; cancelled.Response.Body = new MemoryStream();
    var logger = app.Services.GetRequiredService<ILogger<GlobalExceptionMiddleware>>();
    await new GlobalExceptionMiddleware(_ => throw new OperationCanceledException(cancelled.RequestAborted), logger).InvokeAsync(cancelled);
    Check(cancelled.Response.StatusCode == 499 && cancelled.Response.Body.Length == 0, "Client cancellation does not write a 500 body");
    Check(capture.Entries.Any(e => e.Level == LogLevel.Information && e.Message.Contains("Path: /cancelled,")), "Client cancellation is informational");
    var started = new DefaultHttpContext { RequestServices = app.Services };
    started.Features.Set<IHttpResponseFeature>(new StartedResponse());
    var marker = new InvalidOperationException("started-marker");
    var rethrown = false;
    try { await new GlobalExceptionMiddleware(_ => throw marker, logger).InvokeAsync(started); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, marker)) { rethrown = true; }
    Check(rethrown && started.Response.StatusCode == 200, "Started response is not overwritten; original failure rethrows");
    Console.WriteLine($"PASS: all {checks} error middleware checks.");
}
finally { await app.StopAsync(); }

void Check(bool passed, string message)
{
    if (!passed) throw new Exception("FAIL: " + message);
    checks++; Console.WriteLine("PASS: " + message);
}
async Task Problem(HttpResponseMessage response, int status, string path)
{
    var text = await response.Content.ReadAsStringAsync(); var json = JsonNode.Parse(text)!;
    Check((int)response.StatusCode == status && json["status"]!.GetValue<int>() == status, "HTTP and problem status agree for " + path);
    Check(response.Content.Headers.ContentType?.MediaType == "application/problem+json", "Problem content type for " + path);
    Check(json["instance"]!.GetValue<string>() == path && !string.IsNullOrWhiteSpace(json["traceId"]!.GetValue<string>()), "Problem includes path and trace id for " + path);
    Check(!text.Contains("private-marker") && json["stackTrace"] is null, "Response hides internal exception details for " + path);
    Check(response.Headers.CacheControl?.NoStore == true, "Error response is not cached for " + path);
}
public sealed record Body(string Value);
sealed class StartedResponse : HttpResponseFeature { public override bool HasStarted => true; }
sealed class CaptureLogs : ILoggerProvider
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();
    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);
    public void Dispose() { }
    sealed class Logger(CaptureLogs owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (category.EndsWith(nameof(GlobalExceptionMiddleware))) owner.Entries.Enqueue((level, formatter(state, exception)));
        }
    }
}
