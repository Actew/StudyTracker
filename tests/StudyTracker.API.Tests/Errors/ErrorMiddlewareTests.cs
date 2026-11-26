using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudyTracker.API.Middleware;

namespace StudyTracker.API.Tests.Errors;

public sealed class ErrorMiddlewareTests : IAsyncLifetime
{
    private readonly LogCapture _logs = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(_logs);
        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiErrors.Customize);

        _app = builder.Build();
        _app.UseMiddleware<GlobalExceptionMiddleware>();
        _app.UseStatusCodePages(context => ApiErrors.WriteStatusAsync(context.HttpContext));
        _app.MapGet("/argument", () => Fail(new ArgumentException("private-marker")));
        _app.MapGet("/missing", () => Fail(new KeyNotFoundException("private-marker")));
        _app.MapGet("/unauthorized", () => Fail(new UnauthorizedAccessException("private-marker")));
        _app.MapGet("/unexpected", () => Fail(new InvalidOperationException("private-marker")));
        _app.MapGet("/null-argument", () => Fail(new ArgumentNullException("private-marker")));
        _app.MapGet("/large", () => Fail(new BadHttpRequestException("private-marker", 413)));
        _app.MapGet("/timeout", () => Fail(new OperationCanceledException("private-marker")));
        _app.MapGet("/forbidden", () => Results.StatusCode(403));
        _app.MapGet("/unavailable", () => Results.StatusCode(503));
        _app.MapGet("/ok", () => Results.Ok(new { value = "unchanged" }));
        _app.MapPost("/empty", () => Results.NoContent());
        _app.MapPost("/body", (Body body) => Results.Ok(body));
        _app.MapGet("/conflict", () => Results.Problem(statusCode: 409, title: "Already formatted"));

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("/argument", 400, LogLevel.Warning)]
    [InlineData("/missing", 404, LogLevel.Warning)]
    [InlineData("/unauthorized", 401, LogLevel.Warning)]
    [InlineData("/large", 413, LogLevel.Warning)]
    [InlineData("/unexpected", 500, LogLevel.Error)]
    [InlineData("/null-argument", 500, LogLevel.Error)]
    [InlineData("/timeout", 500, LogLevel.Error)]
    public async Task Exception_ReturnsProblemAndLogs(string path, int status, LogLevel level)
    {
        using var response = await _client.GetAsync(path);

        await AssertProblemAsync(response, status, path);
        Assert.Contains(_logs.Entries, e => e.Level == level && e.Message.Contains($"Path: {path},"));
    }

    [Theory]
    [InlineData("/does-not-exist", 404)]
    [InlineData("/forbidden", 403)]
    [InlineData("/unavailable", 503)]
    public async Task StatusCode_ReturnsProblem(string path, int status)
    {
        using var response = await _client.GetAsync(path);

        await AssertProblemAsync(response, status, path);
    }

    [Fact]
    public async Task MethodNotAllowed_KeepsAllowHeader()
    {
        using var response = await _client.PutAsync("/ok", null);

        await AssertProblemAsync(response, 405, "/ok");
        Assert.Contains("GET", response.Content.Headers.Allow);
    }

    [Fact]
    public async Task UnsupportedMediaType_ReturnsProblem()
    {
        using var content = new StringContent("not-json", Encoding.UTF8, "text/plain");
        using var response = await _client.PostAsync("/body", content);

        await AssertProblemAsync(response, 415, "/body");
    }

    [Fact]
    public async Task NotFound_ReturnsProblemForPlainTextClients()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/does-not-exist");
        request.Headers.Accept.ParseAdd("text/plain");
        using var response = await _client.SendAsync(request);

        await AssertProblemAsync(response, 404, "/does-not-exist");
    }

    [Fact]
    public async Task SuccessResponses_AreNotChanged()
    {
        using var ok = await _client.GetAsync("/ok");
        using var empty = await _client.PostAsync("/empty", null);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("unchanged", (await ok.Content.ReadFromJsonAsync<JsonNode>())!["value"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.NoContent, empty.StatusCode);
        Assert.Empty(await empty.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task ExistingProblem_IsNotWrappedAgain()
    {
        using var response = await _client.GetAsync("/conflict");

        var problem = await response.Content.ReadFromJsonAsync<JsonNode>();
        Assert.Equal("Already formatted", problem!["title"]!.GetValue<string>());
    }

    [Fact]
    public async Task ClientCancellation_Returns499WithoutBody()
    {
        var context = new DefaultHttpContext
        {
            RequestServices = _app.Services,
            RequestAborted = new CancellationToken(true)
        };
        context.Request.Path = "/cancelled";
        context.Response.Body = new MemoryStream();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException(context.RequestAborted), Logger());

        await middleware.InvokeAsync(context);

        Assert.Equal(499, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
        Assert.Contains(_logs.Entries, e => e.Level == LogLevel.Information && e.Message.Contains("Path: /cancelled,"));
    }

    [Fact]
    public async Task StartedResponse_RethrowsOriginalException()
    {
        var context = new DefaultHttpContext { RequestServices = _app.Services };
        context.Features.Set<IHttpResponseFeature>(new StartedResponse());
        var error = new InvalidOperationException("started-marker");
        var middleware = new GlobalExceptionMiddleware(_ => throw error, Logger());

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        Assert.Same(error, thrown);
        Assert.Equal(200, context.Response.StatusCode);
    }

    private static Task<IResult> Fail(Exception exception) => Task.FromException<IResult>(exception);

    private ILogger<GlobalExceptionMiddleware> Logger() =>
        _app.Services.GetRequiredService<ILogger<GlobalExceptionMiddleware>>();

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string path)
    {
        var text = await response.Content.ReadAsStringAsync();
        var problem = JsonNode.Parse(text)!;

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(status, problem["status"]!.GetValue<int>());
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(path, problem["instance"]!.GetValue<string>());
        Assert.False(string.IsNullOrWhiteSpace(problem["traceId"]!.GetValue<string>()));
        Assert.DoesNotContain("private-marker", text);
        Assert.Null(problem["stackTrace"]);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    public sealed record Body(string Value);

    private sealed class StartedResponse : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }

    private sealed class LogCapture : ILoggerProvider
    {
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

        public void Dispose()
        {
        }

        private sealed class Logger(LogCapture owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (category.EndsWith(nameof(GlobalExceptionMiddleware)))
                    owner.Entries.Enqueue((logLevel, formatter(state, exception)));
            }
        }
    }
}
