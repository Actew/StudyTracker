using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
using Microsoft.AspNetCore.RateLimiting;
using StudyTracker.API.Security;
using Microsoft.AspNetCore.Antiforgery;

namespace StudyTracker.API.Controller
{
    [Route("api/[controller]")]
    [ApiController]
    [AutoValidateAntiforgeryToken]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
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
        [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto)
        {
            var result = await _authService.RegisterAsync(dto);

            if (result == null)
            {
                return Problem(statusCode: 409, title: "Kayıt oluşturulamadı.",
                    detail: "Bu e-posta adresi zaten kullanılıyor.");
            }

            SetRefreshTokenCookie(
                result.RefreshToken,
                result.RefreshTokenExpiresAt);
            return Ok(result);
        }
        [HttpPost("login")]
        [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
        [EnableRateLimiting(LoginProtection.RateLimitPolicy)]
        public async Task<ActionResult<AuthResponseDto>> Login(
            LoginDto dto)
        {
            var result = await _authService.LoginAsync(dto);

            if (result == null)
            {
                // Keep missing account, wrong password and lockout indistinguishable.
                return Problem(statusCode: 401, title: "Giriş başarısız.",
                    detail: "Bilgilerinizi kontrol edin veya daha sonra tekrar deneyin.");
            }
            SetRefreshTokenCookie(
                result.RefreshToken,
                result.RefreshTokenExpiresAt);


            return Ok(result);
        }

        [HttpPost("refresh")]
        [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<AuthResponseDto>> RefreshToken()
        {
            Response.Headers["Cache-Control"] = "no-store";

            var refreshToken = Request.Cookies[RefreshTokenCookieName];

            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                DeleteRefreshTokenCookie();
                return Problem(statusCode: 401, title: "Oturum yenilenemedi.",
                    detail: "Tekrar giriş yapın.");
            }

            var response = await _authService.RefreshTokenAsync(
                new RefreshTokenRequestDto
                {
                    RefreshToken = refreshToken
                });

            if (response == null)
            {
                DeleteRefreshTokenCookie();

                return Problem(statusCode: 401, title: "Oturum yenilenemedi.",
                    detail: "Tekrar giriş yapın.");
            }

            SetRefreshTokenCookie(
                response.RefreshToken,
                response.RefreshTokenExpiresAt);

            return Ok(response);
        }

        [HttpPost("revoke")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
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
        public ActionResult<CsrfTokenResponseDto> GetCsrfToken()
        {
            var tokens = _antiforgery.GetAndStoreTokens(HttpContext);

            Response.Headers["Cache-Control"] = "no-store";

            return Ok(new CsrfTokenResponseDto(tokens.RequestToken
                ?? throw new InvalidOperationException("CSRF tokenı oluşturulamadı.")));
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
                CreateRefreshCookieOptions(expiresAt));
            Response.Headers["Cache-Control"] = "no-store";
        }

        private static CookieOptions CreateRefreshCookieOptions(DateTime? expiresAt = null) => new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expiresAt.HasValue ? new DateTimeOffset(expiresAt.Value) : null
        };

        private void DeleteRefreshTokenCookie()
        {
            Response.Cookies.Delete(
                RefreshTokenCookieName,
                CreateRefreshCookieOptions());
        }





    }
}
