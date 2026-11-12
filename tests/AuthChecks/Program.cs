using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Npgsql;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

var settings = new NpgsqlConnectionStringBuilder(
    Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set STUDYTRACKER_TEST_CONNECTION to a test server with CREATE DATABASE permission."));
var testDatabase = "studytracker_auth_test_" + Guid.NewGuid().ToString("N");
settings.Database = "postgres";
await using var admin = new NpgsqlConnection(settings.ConnectionString);
await admin.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE {testDatabase}", admin))
    await create.ExecuteNonQueryAsync();

try
{
    settings.Database = testDatabase;
    var connection = settings.ConnectionString;
    var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
    const string testPassword = "OnlyForIntegrationTests123!";
    const string testKey = "OnlyForIntegrationTests-0123456789-0123456789-0123456789-0123456789";
    var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Jwt:Key"] = testKey,
        ["Jwt:Issuer"] = "auth-checks",
        ["Jwt:Audience"] = "auth-checks",
        ["Jwt:ExpireMinutes"] = "15"
    }).Build();
    var checks = 0;
    await using (var db = new AppDbContext(options))
    {
        if ((await db.Database.GetAppliedMigrationsAsync()).Any())
            throw new InvalidOperationException("Test database must have no applied migrations.");
        await db.GetService<IMigrator>().MigrateAsync("20261109124417_AddLoginProtection");
        var legacyPasswordHash = new PasswordHasher<User>().HashPassword(new User(), testPassword);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO "Users" ("FirstName", "LastName", "Email", "PasswordHash", "CreatedAt")
        VALUES ('Legacy', 'Test', {" Legacy@Example.Test "}, {legacyPasswordHash}, {DateTime.UtcNow})
        """);
        await db.Database.MigrateAsync();
        var legacyUser = await db.Users.AsNoTracking().SingleAsync();
        Check(legacyUser.Email == " Legacy@Example.Test " && legacyUser.NormalizedEmail == "LEGACY@EXAMPLE.TEST",
            "Migration backfills existing email without changing original email");
        await db.Users.Where(u => u.Id == legacyUser.Id).ExecuteDeleteAsync();
    }

    var registered = await Register("lockout@example.test");
    Check(registered != null && !string.IsNullOrEmpty(registered.RefreshToken), "Registration returns refresh token");
    await using (var db = new AppDbContext(options))
    {
        Check(await db.RefreshTokens.AnyAsync(t => t.Token == registered!.RefreshToken), "Registration persists refresh token");
        var user = await db.Users.SingleAsync();
        Check(new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, testPassword) != PasswordVerificationResult.Failed,
            "Registered password can be verified");
        Check(user.NormalizedEmail == "LOCKOUT@EXAMPLE.TEST", "Registration stores normalized email");
    }

    Check(await Register("LOCKOUT@EXAMPLE.TEST") == null, "Duplicate registration ignores email case");
    Check(await Login("  LoCkOuT@ExAmPlE.TeSt  ", testPassword) != null, "Service login normalizes case and surrounding whitespace");

    await Login("lockout@example.test", "wrong");
    await using (var db = new AppDbContext(options))
        Check((await db.Users.SingleAsync()).FailedLoginAttempts == 1, "First failure increments counter");
    Check(await Login("lockout@example.test", testPassword) != null, "Correct password succeeds before lockout");
    await using (var db = new AppDbContext(options))
        Check((await db.Users.SingleAsync()).FailedLoginAttempts == 0, "Success resets previous failures");

    var failures = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Login("lockout@example.test", "wrong")));
    Check(failures.All(r => r == null), "Concurrent wrong passwords rejected");
    DateTime lockedUntil;
    int tokenCount;
    await using (var db = new AppDbContext(options))
    {
        var user = await db.Users.SingleAsync();
        Check(user.FailedLoginAttempts == 5, "Parallel failures cannot lose updates or extend counter beyond lockout");
        Check(user.LockoutEndAt > DateTime.UtcNow && user.LockoutEndAt <= DateTime.UtcNow.AddMinutes(5), "Five failures produce five-minute lockout");
        lockedUntil = user.LockoutEndAt!.Value;
        tokenCount = await db.RefreshTokens.CountAsync();
    }
    Check(await Login("lockout@example.test", testPassword) == null, "Correct password blocked during lockout");
    await using (var db = new AppDbContext(options))
    {
        Check((await db.Users.SingleAsync()).LockoutEndAt == lockedUntil, "Blocked requests do not extend lockout");
        Check(await db.RefreshTokens.CountAsync() == tokenCount, "Locked account receives no new token");
        await db.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEndAt, DateTime.UtcNow.AddSeconds(-1)));
    }
    await Login("lockout@example.test", "wrong");
    await using (var db = new AppDbContext(options))
    {
        var user = await db.Users.SingleAsync();
        Check(user.FailedLoginAttempts == 1 && user.LockoutEndAt == null, "Expired lockout starts a fresh attempt sequence");
    }
    var shortLogin = await Login("lockout@example.test", testPassword);
    Check(shortLogin != null, "Login works after lockout expires");
    await using (var db = new AppDbContext(options))
    {
        var user = await db.Users.SingleAsync();
        Check(user.FailedLoginAttempts == 0 && user.LockoutEndAt == null, "Success clears counter and lockout");
        var token = await db.RefreshTokens.SingleAsync(t => t.Token == shortLogin!.RefreshToken);
        Check(token.ExpiresAt - token.CreatedAt == TimeSpan.FromDays(1), "RememberMe false lasts one day");
    }
    var remembered = await Login("lockout@example.test", testPassword, true);
    DateTime expiresAt;
    await using (var db = new AppDbContext(options))
    {
        var token = await db.RefreshTokens.SingleAsync(t => t.Token == remembered!.RefreshToken);
        Check(token.ExpiresAt - token.CreatedAt == TimeSpan.FromDays(30), "RememberMe true lasts thirty days");
        expiresAt = token.ExpiresAt;
    }
    await using (var db = new AppDbContext(options))
    {
        var renewed = await Service(db).RefreshTokenAsync(new() { RefreshToken = remembered!.RefreshToken });
        Check(renewed != null, "Active refresh token can rotate");
        Check((await db.RefreshTokens.SingleAsync(t => t.Token == renewed!.RefreshToken)).ExpiresAt == expiresAt,
            "Refresh preserves absolute session expiration");
    }
    await using (var db = new AppDbContext(options))
        Check(await Service(db).RefreshTokenAsync(new() { RefreshToken = remembered!.RefreshToken }) == null, "Revoked token is rejected");
    await using (var db = new AppDbContext(options))
    {
        await db.RefreshTokens.Where(t => t.Token == shortLogin!.RefreshToken)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        Check(await Service(db).RefreshTokenAsync(new() { RefreshToken = shortLogin!.RefreshToken }) == null, "Expired token is rejected");
    }
    await Register("independent@example.test");
    await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Login("lockout@example.test", "wrong")));
    Check(await Login("independent@example.test", testPassword) != null, "Lockout is account-specific");

    // Launch the real API with isolated configuration; never use development data or keys.
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var assembly = typeof(AuthService).Assembly.Location;
    var start = new ProcessStartInfo("dotnet")
    {
        WorkingDirectory = Path.GetDirectoryName(assembly)!,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    start.ArgumentList.Add(assembly);
    start.ArgumentList.Add("--urls");
    start.ArgumentList.Add($"https://localhost:{port}");
    start.ArgumentList.Add("--environment");
    start.ArgumentList.Add("Development");
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Database__Password"] = settings.Password;
    start.Environment["Jwt__Key"] = testKey;
    start.Environment["Jwt__Issuer"] = "auth-checks";
    start.Environment["Jwt__Audience"] = "auth-checks";
    start.Environment["Jwt__ExpireMinutes"] = "15";
    using var api = Process.Start(start) ?? throw new InvalidOperationException("Could not start test API.");
    var output = api.StandardOutput.ReadToEndAsync();
    var errors = api.StandardError.ReadToEndAsync();
    try
    {
        using var client = new HttpClient { BaseAddress = new Uri($"https://localhost:{port}"), Timeout = TimeSpan.FromSeconds(10) };
        var ready = false;
        for (var i = 0; i < 80; i++)
        {
            if (api.HasExited) throw new Exception("Test API exited: " + await errors);
            try
            {
                using var probe = await client.GetAsync("/swagger/v1/swagger.json");
                ready = probe.IsSuccessStatusCode;
            }
            catch (HttpRequestException) { }
            if (ready) break;
            await Task.Delay(250);
        }
        Check(ready, "Real API starts with isolated configuration");
        var csrf = await client.GetFromJsonAsync<System.Text.Json.Nodes.JsonNode>("/api/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf!["csrfToken"]!.GetValue<string>());
        using var success = await client.PostAsJsonAsync("/api/auth/login", new { email = "INDEPENDENT@EXAMPLE.TEST", password = testPassword, rememberMe = false });
        Check(success.StatusCode == HttpStatusCode.OK, "HTTP login ignores email case");
        using var duplicate = await client.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Duplicate",
            lastName = "Test",
            email = "INDEPENDENT@EXAMPLE.TEST",
            password = testPassword,
            confirmPassword = testPassword
        });
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
            (await duplicate.Content.ReadAsStringAsync()).Contains("zaten kullanılıyor"),
            "HTTP duplicate registration reports existing email");
        string? failureBody = null;
        for (var i = 0; i < 9; i++)
        {
            using var denied = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = i == 0 ? "lockout@example.test" : "missing@example.test",
                password = testPassword,
                rememberMe = false
            });
            Check(denied.StatusCode == HttpStatusCode.Unauthorized, "HTTP invalid/locked login returns 401");
            var problem = await denied.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonNode>();
            var body = $"{problem!["status"]}|{problem["title"]}|{problem["detail"]}";
            if (failureBody == null) failureBody = body;
            Check(body == failureBody, "Locked and missing accounts use same response");
        }
        using var limited = await client.PostAsJsonAsync("/api/auth/login", new { email = "independent@example.test", password = testPassword });
        Check(limited.StatusCode == HttpStatusCode.TooManyRequests, "Eleventh login request receives 429");
        Check(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero, "Rate limit supplies Retry-After");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.7");
        using var spoofed = await client.PostAsJsonAsync("/api/auth/login", new { email = "independent@example.test", password = testPassword });
        Check(spoofed.StatusCode == HttpStatusCode.TooManyRequests, "Untrusted forwarded header cannot bypass IP limit");
    }
    finally
    {
        if (!api.HasExited) api.Kill(entireProcessTree: true);
        await api.WaitForExitAsync();
        await Task.WhenAll(output, errors);
    }
    var registrations = await Task.WhenAll(Register("Race@Example.Test"), Register("race@example.test"));
    Check(registrations.Count(r => r != null) == 1, "Concurrent equivalent registrations create only one account");
    await using (var db = new AppDbContext(options))
        Check(await db.Users.CountAsync(u => u.NormalizedEmail == "RACE@EXAMPLE.TEST") == 1,
            "Unique normalized email index prevents duplicate accounts");
    Console.WriteLine($"All {checks} auth checks passed.");

    AuthService Service(AppDbContext db) => new(db, config, new PasswordHasher<User>());
    async Task<AuthResponseDto?> Register(string email)
    {
        await using var db = new AppDbContext(options);
        return await Service(db).RegisterAsync(new RegisterDto
        {
            FirstName = "Integration",
            LastName = "Test",
            Email = email,
            Password = testPassword,
            ConfirmPassword = testPassword
        });
    }
    async Task<AuthResponseDto?> Login(string email, string password, bool remember = false)
    {
        await using var db = new AppDbContext(options);
        return await Service(db).LoginAsync(new LoginDto { Email = email, Password = password, RememberMe = remember });
    }
    void Check(bool passed, string description)
    {
        if (!passed) throw new Exception("FAIL: " + description);
        checks++;
        Console.WriteLine("PASS: " + description);
    }

}
finally
{
    NpgsqlConnection.ClearAllPools();
    // The database name is generated above; the application database is never selected.
    await using var drop = new NpgsqlCommand($"DROP DATABASE {testDatabase} WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}
