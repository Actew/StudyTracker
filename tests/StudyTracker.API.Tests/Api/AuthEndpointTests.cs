using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Api;

public sealed class AuthEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData(ApiFactory.Frontend, true)]
    [InlineData("https://untrusted.example", false)]
    [InlineData("http://localhost:5173", false)]
    public async Task Cors_AllowsOnlyConfiguredOrigin(string origin, bool allowed)
    {
        using var client = api.CreateApiClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/Auth/refresh");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-token,authorization");

        using var response = await client.Http.SendAsync(request);

        var hasOrigin = response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins);
        Assert.Equal(allowed, hasOrigin);
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(origins!));
            Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        }
    }

    [Fact]
    public async Task MissingToken_Returns401WithCorsHeaders()
    {
        using var client = api.CreateApiClient();
        client.Http.DefaultRequestHeaders.Add("Origin", ApiFactory.Frontend);

        using var response = await client.Http.GetAsync("/api/Study");

        await response.AssertStatusAsync(HttpStatusCode.Unauthorized);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
        Assert.Equal(ApiFactory.Frontend, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("Retry-After", Assert.Single(response.Headers.GetValues("Access-Control-Expose-Headers")));
    }

    [Theory]
    [InlineData("/api/Study")]
    [InlineData("/api/StudySession")]
    public async Task Endpoints_RequireToken(string path)
    {
        using var client = api.CreateApiClient();

        await client.Http.GetAsync(path).AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidToken_Returns401(bool expired)
    {
        using var client = api.CreateApiClient();
        client.UseToken(expired ? CreateToken(DateTime.UtcNow.AddSeconds(-1)) : "not-a-jwt");

        await client.Http.GetAsync("/api/Study").AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TokenWithoutUserId_Returns401WithCorsHeaders()
    {
        using var client = api.CreateApiClient();
        client.Http.DefaultRequestHeaders.Add("Origin", ApiFactory.Frontend);
        client.UseToken(CreateToken(DateTime.UtcNow.AddMinutes(5)));

        using var response = await client.Http.GetAsync("/api/Study");

        await response.AssertStatusAsync(HttpStatusCode.Unauthorized);
        Assert.Equal(ApiFactory.Frontend, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task AuthPost_RequiresCsrfToken()
    {
        using var client = api.CreateApiClient();
        using var invalid = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/revoke");
        invalid.Headers.Add("X-CSRF-TOKEN", "invalid");

        await client.Http.PostAsync("/api/Auth/revoke", null).AssertStatusAsync(HttpStatusCode.BadRequest);
        await client.Http.SendAsync(invalid).AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_SetsSecureRefreshCookie()
    {
        using var client = api.CreateApiClient();

        using var response = await client.PostRegisterAsync(TestData.Email());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var setCookie = string.Join(";", response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Null((await response.ReadJsonAsync())["refreshToken"]);
        Assert.True(client.RefreshCookie?.HttpOnly);
        Assert.True(client.RefreshCookie?.Secure);
    }

    [Fact]
    public async Task Register_ExistingEmail_Returns409()
    {
        using var client = api.CreateApiClient();
        var email = TestData.Email();
        await client.RegisterAsync(email);

        using var response = await client.PostRegisterAsync(email.ToUpperInvariant());

        await response.AssertStatusAsync(HttpStatusCode.Conflict);
        Assert.Contains("zaten kullanılıyor", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_IgnoresEmailCase()
    {
        using var client = api.CreateApiClient();
        var email = TestData.Email();
        await client.RegisterAsync(email);

        await client.PostLoginAsync(email.ToUpperInvariant()).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_LockedAndUnknownAccountsGetSameResponse()
    {
        using var client = api.CreateApiClient();
        var email = TestData.Email();
        await client.RegisterAsync(email);
        await using (var db = api.Database.CreateContext())
        {
            await db.Users.Where(u => u.NormalizedEmail == email.ToUpperInvariant())
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.FailedLoginAttempts, 5)
                    .SetProperty(u => u.LockoutEndAt, DateTime.UtcNow.AddMinutes(5)));
        }

        using var locked = await client.PostLoginAsync(email);
        using var unknown = await client.PostLoginAsync(TestData.Email());

        await locked.AssertStatusAsync(HttpStatusCode.Unauthorized);
        await unknown.AssertStatusAsync(HttpStatusCode.Unauthorized);
        var lockedBody = await locked.ReadJsonAsync();
        var unknownBody = await unknown.ReadJsonAsync();
        Assert.Equal(lockedBody["title"]!.GetValue<string>(), unknownBody["title"]!.GetValue<string>());
        Assert.Equal(lockedBody["detail"]?.ToJsonString(), unknownBody["detail"]?.ToJsonString());
    }

    [Fact]
    public async Task Login_IsRateLimitedPerClient()
    {
        using var client = api.CreateApiClient();
        var email = TestData.Email();
        await client.RegisterAsync(email);
        for (var i = 0; i < 10; i++)
            await client.PostLoginAsync(TestData.Email()).AssertStatusAsync(HttpStatusCode.Unauthorized);

        using var limited = await client.PostLoginAsync(email);
        client.Http.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.7");
        using var forwarded = await client.PostLoginAsync(email);
        using var otherClient = api.CreateApiClient();

        await limited.AssertStatusAsync(HttpStatusCode.TooManyRequests);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.TooManyRequests, forwarded.StatusCode);
        await otherClient.PostLoginAsync(email).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_RotatesCookieWithoutExtendingIt()
    {
        using var client = api.CreateApiClient();
        var email = TestData.Email();
        await client.RegisterAsync(email);
        await client.PostLoginAsync(email).AssertStatusAsync(HttpStatusCode.OK);
        var before = client.RefreshCookie!;

        await client.PostAuthAsync("refresh").AssertStatusAsync(HttpStatusCode.OK);

        var after = client.RefreshCookie!;
        Assert.NotEqual(before.Value, after.Value);
        Assert.Equal(before.Expires, after.Expires);
    }

    [Fact]
    public async Task Revoke_EndsSession()
    {
        using var client = api.CreateApiClient();
        await client.RegisterAsync(TestData.Email());

        await client.PostAuthAsync("revoke").AssertStatusAsync(HttpStatusCode.NoContent);
        await client.PostAuthAsync("refresh").AssertStatusAsync(HttpStatusCode.Unauthorized);
        await client.PostAuthAsync("revoke").AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Null(client.RefreshCookie);
    }

    [Fact]
    public async Task Refresh_WithInvalidCookie_DeletesIt()
    {
        using var client = api.CreateApiClient();
        client.Cookies.Add(client.Http.BaseAddress!,
            new Cookie("__Host-studytarcker-refresh", "invalid-token", "/") { Secure = true });

        await client.PostAuthAsync("refresh").AssertStatusAsync(HttpStatusCode.Unauthorized);

        Assert.Null(client.RefreshCookie);
    }

    private static string CreateToken(DateTime expires) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: ApiFactory.JwtIssuer,
            audience: ApiFactory.JwtIssuer,
            notBefore: expires.AddMinutes(-10),
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ApiFactory.JwtKey)),
                SecurityAlgorithms.HmacSha256)));
}
