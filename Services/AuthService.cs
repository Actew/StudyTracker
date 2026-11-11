using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Security;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using static System.Net.WebRequestMethods;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration.UserSecrets;
using Npgsql;

namespace StudyTracker.API.Services
{
    public class AuthService : IAuthService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly IPasswordHasher<User> _passwordHasher;


        public AuthService(
            AppDbContext context,
            IConfiguration configuration,
            IPasswordHasher<User> passwordHasher)
        {
            _context = context;
            _configuration = configuration;
            _passwordHasher = passwordHasher;
        }
        public async Task<AuthResponseDto?> RegisterAsync(RegisterDto dto)
        {
            var normalizedEmail = NormalizeEmail(dto.Email);

            var userExist = await _context.Users
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail);

            if (userExist)
            {
                return null;
            }

            var user = new User
            {
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Email = dto.Email.Trim(),
                NormalizedEmail = normalizedEmail
            };

            user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

            _context.Users.Add(user);

            var refreshToken = CreateRefreshToken(user);
            _context.RefreshTokens.Add(refreshToken);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (
                ex.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: "IX_Users_NormalizedEmail"
                })
            {
                return null;
            }

            var response = CreateAuthResponse(user);
            response.RefreshToken = refreshToken.Token;

            response.RefreshTokenExpiresAt = refreshToken.ExpiresAt;
  
            return response;

        }
        public async Task<AuthResponseDto?> LoginAsync(LoginDto dto)
        {
            // A PostgreSQL row lock serializes login decisions for this account,
            // including requests handled by different API instances.
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var normalizedEmail = NormalizeEmail(dto.Email);

            var user = await _context.Users
                .FromSqlInterpolated($"""
                    SELECT * FROM "Users"
                    WHERE "NormalizedEmail" = {normalizedEmail}
                    FOR UPDATE
                    """)
                .FirstOrDefaultAsync();

            if (user == null)
            {
                return null;
            }

            // Read the clock after acquiring the lock, not before waiting for it.
            var now = DateTime.UtcNow;

            if (user.LockoutEndAt.HasValue && user.LockoutEndAt.Value > now)
            {
                return null;
            }

            if (user.LockoutEndAt.HasValue)
            {
                user.FailedLoginAttempts = 0;
                user.LockoutEndAt = null;
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                dto.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                user.FailedLoginAttempts++;

                if (user.FailedLoginAttempts >= LoginProtection.MaxFailedAttempts)
                {
                    user.LockoutEndAt = now.AddMinutes(LoginProtection.LockoutMinutes);
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return null;
            }

            user.FailedLoginAttempts = 0;
            user.LockoutEndAt = null;

            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

            }



            var refreshToken = CreateRefreshToken(user, dto.RememberMe);
            _context.RefreshTokens.Add(refreshToken);

            var response = CreateAuthResponse(user);
            response.RefreshToken = refreshToken.Token;

            response.RefreshTokenExpiresAt = refreshToken.ExpiresAt;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return response;
        }

        private static string NormalizeEmail(string email)
        {
            return email.Trim().ToUpperInvariant();
        }

        private AuthResponseDto CreateAuthResponse(User user)
        {
            if (!int.TryParse(
                _configuration["JWT:ExpireMinutes"],
                out var expiresMinutes)
                 || expiresMinutes <= 0)

            {
                throw new InvalidOperationException(
                    "Jwt:ExpireMinutes must be a positive integer.");
            }

            var expiresAt = DateTime.UtcNow.AddMinutes(expiresMinutes);

            var token = GenerateJwtToken(user, expiresAt);

            return new AuthResponseDto
            {
                AccessToken = token,
                ExpiresAt = expiresAt,
                User = new UserDto
                {
                    Id = user.Id,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = user.Email
                }
            };
         }


        private string GenerateJwtToken(
            User user,
            DateTime expiresAt)
        //Claim = Token'ın içinde bulunan, sunucunun doğruladığı kullanıcı bilgisi.
        //Claim'ler kullanıcının yazdığı bilgiler değildir.

        //Sunucu doğruladıktan sonra sunucu tarafından token'ın içine yazılırlar.

        //Bu yüzden claim'lere güvenebiliriz.

        //Kullanıcı bilgilerini (Claims) hazırlıyoruz.

        //Kimin ürettiğini (Issuer) belirtiyoruz.
        //Kimin kullanacağını (Audience) belirtiyoruz.
        //Ne zaman biteceğini (Expires) belirtiyoruz.
        //Gizli anahtar (Secret Key) ile imzalıyoruz.
        //En sonunda bunu istemcinin taşıyabileceği tek bir string haline getiriyoruz.
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email)
            };

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: expiresAt,
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }
        private string GenerateRefreshToken()
        {
            var randomBytes = RandomNumberGenerator.GetBytes(64);

            return Convert.ToBase64String(randomBytes);
        }

        public async Task<AuthResponseDto?> RefreshTokenAsync(RefreshTokenRequestDto dto)

        {
            var existingRefreshToken = await _context.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(rt => rt.Token == dto.RefreshToken);

            var now = DateTime.UtcNow;

            if (existingRefreshToken == null ||
                existingRefreshToken.ExpiresAt <= now)
                return null;

            if (existingRefreshToken.RevokedAt != null)
            {
                return null;
            }


            existingRefreshToken.RevokedAt = now;

            var newRefreshTokenValue = GenerateRefreshToken();

            var newRefreshToken = new RefreshToken
            {
                Token = newRefreshTokenValue,
                UserId = existingRefreshToken.UserId,
                CreatedAt = now,
                ExpiresAt = existingRefreshToken.ExpiresAt
            };

            _context.RefreshTokens.Add(newRefreshToken);

            await _context.SaveChangesAsync();

            var response = CreateAuthResponse(existingRefreshToken.User);
            response.RefreshTokenExpiresAt = newRefreshToken.ExpiresAt;

            response.RefreshToken = newRefreshTokenValue;

            return response;
        }


        private RefreshToken CreateRefreshToken(
            User user,
            bool rememberMe = false)
        {
            var now = DateTime.UtcNow;
            var lifetimeDays = rememberMe ? 30 : 1;

            return new RefreshToken
            {
                Token = GenerateRefreshToken(),
                User = user,
                CreatedAt = now,
                ExpiresAt = now.AddDays(lifetimeDays)
            };
        }

        public async Task<bool> RevokeTokenAsync(RevokeTokenRequestDto dto)
        {
            var refreshToken = await _context.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.Token == dto.RefreshToken);

            if (refreshToken == null)
                return false;

            if (refreshToken.RevokedAt != null)
                return false;

            refreshToken.RevokedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return true;
        }
    }
    
}
