using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
using Microsoft.AspNetCore.RateLimiting;
using StudyTracker.API.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.HttpLogging;

namespace StudyTracker.API.Controller
{
    [Route("api/[controller]")]
    [ApiController]
    [AutoValidateAntiforgeryToken]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        private readonly IAntiforgery _antiforgery;

        public AuthController(
            IAuthService authService,
             IAntiforgery antiforgery)
        {
            _authService = authService;
            _antiforgery = antiforgery;
        }

        [HttpPost("register")]
        public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto)
        {
            var result = await _authService.RegisterAsync(dto);

            if (result == null)
            {
                return BadRequest("Bu e-posta adresi zaten kullanılıyor.");
            }

            SetRefreshTokenCookie(
                result.RefreshToken,
                result.RefreshTokenExpiresAt);
            return Ok(result);
        }
        [HttpPost("login")]
        [EnableRateLimiting(LoginProtection.RateLimitPolicy)]
        public async Task<ActionResult<AuthResponseDto>> Login(
            LoginDto dto)
        {
            var result = await _authService.LoginAsync(dto);

            if (result == null)
            {
                // Keep missing account, wrong password and lockout indistinguishable.
                return Unauthorized("Giriş başarısız. Bilgilerinizi kontrol edin veya daha sonra tekrar deneyin.");
            }
            SetRefreshTokenCookie(
                result.RefreshToken,
                result.RefreshTokenExpiresAt);


            return Ok(result);
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken()
        {
            Response.Headers["Cache-Control"] = "no-store";

            var refreshToken = Request.Cookies[RefreshTokenCookieName];

            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return Unauthorized("Oturum yenilenemedi. Tekrar giriş yapın.");
            }

            var response = await _authService.RefreshTokenAsync(
                new RefreshTokenRequestDto
                {
                    RefreshToken = refreshToken
                });

            if (response == null)
            {
                DeleteRefreshTokenCookie();

                return Unauthorized("Oturum yenilenemedi. Tekrar giriş yapın.");
            }

            SetRefreshTokenCookie(
                response.RefreshToken,
                response.RefreshTokenExpiresAt);

            return Ok(response);
        }

        [HttpPost("revoke")]
        public async Task<IActionResult> RevokeToken()
        {
            Response.Headers["Cache-Control"] = "no-store";

            var refreshToken = Request.Cookies[RefreshTokenCookieName];

            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                await _authService.RevokeTokenAsync(
                    new RevokeTokenRequestDto
                    {
                        RefreshToken = refreshToken
                    });
            }

            DeleteRefreshTokenCookie();

            return NoContent();
        }

        [HttpGet("csrf")]
        public IActionResult GetCsrfToken()
        {
            var tokens = _antiforgery.GetAndStoreTokens(HttpContext);

            Response.Headers["Cache-Control"] = "no-store";

            return Ok(new
            {
                CsrfToken = tokens.RequestToken
            });
        }

        private const string RefreshTokenCookieName =
            "__Host-studytarcker-refresh";

        private void SetRefreshTokenCookie(
            string refreshToken,
            DateTime expiresAt)

        {
            Response.Cookies.Append(
                RefreshTokenCookieName,
                refreshToken,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Strict,
                    Path = "/",
                    Expires = new DateTimeOffset(expiresAt)
                });
            Response.Headers["Cache-Control"] = "no-store";
        }

        private void DeleteRefreshTokenCookie()
        {
            Response.Cookies.Delete(
                RefreshTokenCookieName,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Strict,
                    Path = "/"
                });
        }





            }
}
