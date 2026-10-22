using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using static System.Net.WebRequestMethods;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration.UserSecrets;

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
            var userExists = await _context.Users
                .AnyAsync(u => u.Email == dto.Email);

            if (userExists)
            {
                return null;
            }

            var passwordHasher = new PasswordHasher<User>();

            var hashedPassword =
                passwordHasher.HashPassword(null!, dto.Password);

            var user = new User
            {
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Email = dto.Email,
                PasswordHash = hashedPassword
            };

            _context.Users.Add(user);

            await _context.SaveChangesAsync();
  
            return CreateAuthResponse(user);

        }
        public async Task<AuthResponseDto?> LoginAsync(LoginDto dto)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == dto.Email);

            if (user == null)
            {
                return null;
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                dto.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                return null;
            }

            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

                await _context.SaveChangesAsync();
            }

            

            var refreshTokenValue = GenerateRefreshToken();

            var refreshToken = new RefreshToken
            {
                Token = refreshTokenValue,
                UserId = user.Id,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7)

            };

            _context.RefreshTokens.Add(refreshToken);

            await _context.SaveChangesAsync();

            var response = CreateAuthResponse(user);

            response.RefreshToken = refreshTokenValue;
            
            return response;
        }

        private AuthResponseDto CreateAuthResponse(User user)
        {
            var token = GenerateJwtToken(user);

            return new AuthResponseDto
            {
                AccessToken = token,

                ExpiresAt = DateTime.UtcNow.AddMinutes(
                    Convert.ToDouble(_configuration["Jwt:ExpiresMinutes"])),

                    User = new UserDto
                    {
                        Id = user.Id,
                        FirstName = user.FirstName,
                        LastName = user.LastName,
                        Email = user.Email
                    }
            };
        }


        private string GenerateJwtToken(User user)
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
                expires: DateTime.UtcNow.AddMinutes(
                    Convert.ToDouble(_configuration["Jwt:ExpireMinutes"])),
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

            if (existingRefreshToken == null)
                return null;

            if (existingRefreshToken.RevokedAt != null)
                return null;

            existingRefreshToken.RevokedAt = DateTime.UtcNow;

            var newRefreshTokenValue = GenerateRefreshToken();

            var newRefreshToken = new RefreshToken
            {
                Token = newRefreshTokenValue,
                UserId = existingRefreshToken.UserId,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            };

            _context.RefreshTokens.Add(newRefreshToken);

            await _context.SaveChangesAsync();

            var response = CreateAuthResponse(existingRefreshToken.User);

            response.RefreshToken = newRefreshTokenValue;

            return response;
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