using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyTracker.API.Models;

namespace StudyTracker.API.Tests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string JwtKey = "test-only-signing-key-0123456789-0123456789";
    public const string JwtIssuer = "tests";
    public const string Frontend = "https://localhost:5173";

    private int _clients;

    public TestDatabase Database { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync();
        await Database.MigrateAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (db.Database.GetDbConnection().Database != Database.Name)
            throw new InvalidOperationException("The API is not using the test database.");
    }

    public ApiClient CreateApiClient()
    {
        // Each client gets its own address so the login rate limit is per client.
        var number = Interlocked.Increment(ref _clients);
        var address = IPAddress.Parse($"10.0.{number / 250}.{number % 250 + 1}");
        var cookies = new CookieContainer();
        var handler = new CookieContainerHandler(cookies)
        {
            InnerHandler = Server.CreateHandler(context => context.Connection.RemoteIpAddress = address)
        };
        return new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("https://localhost") }, cookies);
    }

    public async Task<ApiClient> CreateUserClientAsync()
    {
        var client = CreateApiClient();
        var account = await client.RegisterAsync(TestData.Email());
        client.UseToken(account["accessToken"]!.GetValue<string>());
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", Database.ConnectionString);
        builder.UseSetting("Database:Password", Database.Password ?? "");
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Jwt:Issuer", JwtIssuer);
        builder.UseSetting("Jwt:Audience", JwtIssuer);
        builder.UseSetting("Frontend:AllowedOrigins:0", Frontend);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Database is not null)
            await Database.DisposeAsync();
    }
}
