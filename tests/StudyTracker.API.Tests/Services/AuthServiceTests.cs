using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Services;

public sealed class AuthServiceTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const string Password = "Test-only-password-123!";

    private static readonly IConfiguration Config = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "test-only-signing-key-0123456789-0123456789",
            ["Jwt:Issuer"] = "tests",
            ["Jwt:Audience"] = "tests",
            ["Jwt:ExpireMinutes"] = "15"
        })
        .Build();

    private readonly TestDatabase _database = fixture.Database;

    [Fact]
    public async Task Register_StoresUserAndRefreshToken()
    {
        var email = TestData.Email();

        var result = await RegisterAsync(email);

        Assert.False(string.IsNullOrEmpty(result?.RefreshToken));
        await using var db = _database.CreateContext();
        var user = await FindUserAsync(db, email);
        Assert.Equal(email.ToUpperInvariant(), user.NormalizedEmail);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, Password));
        Assert.True(await db.RefreshTokens.AnyAsync(t => t.Token == result!.RefreshToken));
    }

    [Fact]
    public async Task Register_RejectsSameEmailWithDifferentCase()
    {
        var email = TestData.Email();
        await RegisterAsync(email);

        Assert.Null(await RegisterAsync(email.ToUpperInvariant()));
    }

    [Fact]
    public async Task Register_ConcurrentSameEmail_CreatesOneUser()
    {
        var email = TestData.Email();

        var results = await Task.WhenAll(RegisterAsync(email.ToUpperInvariant()), RegisterAsync(email));

        Assert.Single(results, r => r is not null);
        await using var db = _database.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == email.ToUpperInvariant()));
    }

    [Fact]
    public async Task Login_IgnoresCaseAndSurroundingSpaces()
    {
        var email = TestData.Email();
        await RegisterAsync(email);

        Assert.NotNull(await LoginAsync($"  {email.ToUpperInvariant()}  ", Password));
    }

    [Fact]
    public async Task Login_SuccessResetsFailedAttempts()
    {
        var email = TestData.Email();
        await RegisterAsync(email);

        await LoginAsync(email, "wrong");
        Assert.Equal(1, (await GetUserAsync(email)).FailedLoginAttempts);

        Assert.NotNull(await LoginAsync(email, Password));
        Assert.Equal(0, (await GetUserAsync(email)).FailedLoginAttempts);
    }

    [Fact]
    public async Task Login_LocksAccountAfterFiveFailures()
    {
        var email = TestData.Email();
        await RegisterAsync(email);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => LoginAsync(email, "wrong")));

        Assert.All(results, r => Assert.Null(r));
        var user = await GetUserAsync(email);
        Assert.Equal(5, user.FailedLoginAttempts);
        Assert.InRange(user.LockoutEndAt!.Value, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(5));

        var tokens = await CountTokensAsync(user.Id);
        Assert.Null(await LoginAsync(email, Password));
        Assert.Equal(user.LockoutEndAt, (await GetUserAsync(email)).LockoutEndAt);
        Assert.Equal(tokens, await CountTokensAsync(user.Id));
    }

    [Fact]
    public async Task Login_AfterLockoutExpires_StartsOver()
    {
        var email = TestData.Email();
        await RegisterAsync(email);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => LoginAsync(email, "wrong")));
        await using (var db = _database.CreateContext())
        {
            await db.Users.Where(u => u.NormalizedEmail == email.ToUpperInvariant())
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEndAt, DateTime.UtcNow.AddSeconds(-1)));
        }

        await LoginAsync(email, "wrong");
        var user = await GetUserAsync(email);
        Assert.Equal(1, user.FailedLoginAttempts);
        Assert.Null(user.LockoutEndAt);

        Assert.NotNull(await LoginAsync(email, Password));
        user = await GetUserAsync(email);
        Assert.Equal(0, user.FailedLoginAttempts);
        Assert.Null(user.LockoutEndAt);
    }

    [Fact]
    public async Task Lockout_OnlyAffectsThatAccount()
    {
        var locked = TestData.Email();
        var other = TestData.Email();
        await RegisterAsync(locked);
        await RegisterAsync(other);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => LoginAsync(locked, "wrong")));

        Assert.Null(await LoginAsync(locked, Password));
        Assert.NotNull(await LoginAsync(other, Password));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 30)]
    public async Task Login_RememberMeSetsTokenLifetime(bool rememberMe, int days)
    {
        var email = TestData.Email();
        await RegisterAsync(email);

        var result = await LoginAsync(email, Password, rememberMe);

        var token = await GetTokenAsync(result!.RefreshToken);
        Assert.Equal(TimeSpan.FromDays(days), token.ExpiresAt - token.CreatedAt);
    }

    [Fact]
    public async Task Refresh_RotatesTokenAndKeepsExpiry()
    {
        var email = TestData.Email();
        await RegisterAsync(email);
        var login = await LoginAsync(email, Password, rememberMe: true);
        var original = await GetTokenAsync(login!.RefreshToken);

        var renewed = await RefreshAsync(login.RefreshToken);

        Assert.NotNull(renewed);
        Assert.Equal(original.ExpiresAt, (await GetTokenAsync(renewed.RefreshToken)).ExpiresAt);
        Assert.Null(await RefreshAsync(login.RefreshToken));
    }

    [Fact]
    public async Task Refresh_RejectsExpiredToken()
    {
        var email = TestData.Email();
        await RegisterAsync(email);
        var login = await LoginAsync(email, Password);
        await using (var db = _database.CreateContext())
        {
            await db.RefreshTokens.Where(t => t.Token == login!.RefreshToken)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        }

        Assert.Null(await RefreshAsync(login!.RefreshToken));
    }

    private static AuthService CreateService(AppDbContext db) => new(db, Config, new PasswordHasher<User>());

    private async Task<AuthResponseDto?> RegisterAsync(string email)
    {
        await using var db = _database.CreateContext();
        return await CreateService(db).RegisterAsync(new RegisterDto
        {
            FirstName = "Test",
            LastName = "User",
            Email = email,
            Password = Password,
            ConfirmPassword = Password
        });
    }

    private async Task<AuthResponseDto?> LoginAsync(string email, string password, bool rememberMe = false)
    {
        await using var db = _database.CreateContext();
        return await CreateService(db).LoginAsync(new LoginDto { Email = email, Password = password, RememberMe = rememberMe });
    }

    private async Task<AuthResponseDto?> RefreshAsync(string refreshToken)
    {
        await using var db = _database.CreateContext();
        return await CreateService(db).RefreshTokenAsync(new RefreshTokenRequestDto { RefreshToken = refreshToken });
    }

    private async Task<User> GetUserAsync(string email)
    {
        await using var db = _database.CreateContext();
        return await FindUserAsync(db, email);
    }

    private static Task<User> FindUserAsync(AppDbContext db, string email) =>
        db.Users.AsNoTracking().SingleAsync(u => u.NormalizedEmail == email.ToUpperInvariant());

    private async Task<RefreshToken> GetTokenAsync(string token)
    {
        await using var db = _database.CreateContext();
        return await db.RefreshTokens.AsNoTracking().SingleAsync(t => t.Token == token);
    }

    private async Task<int> CountTokensAsync(int userId)
    {
        await using var db = _database.CreateContext();
        return await db.RefreshTokens.CountAsync(t => t.UserId == userId);
    }
}
