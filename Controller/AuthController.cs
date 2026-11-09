using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
using Microsoft.AspNetCore.RateLimiting;
using StudyTracker.API.Security;


namespace StudyTracker.API.Controller
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("register")]
        public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto)
        {
            var result = await _authService.RegisterAsync(dto);

            if(result == null)
            {
                return BadRequest("Bu e-posta adresi zaten kullanılıyor.");
            }
            return Ok(result);
        }
        [HttpPost("login")]
        [EnableRateLimiting(LoginProtection.RateLimitPolicy)]
        public async Task<ActionResult<AuthResponseDto>> Login(
            LoginDto dto)
        {
            var result = await _authService.LoginAsync(dto);

            if(result  ==null)
            {
                // Keep missing account, wrong password and lockout indistinguishable.
                return Unauthorized("Giriş başarısız. Bilgilerinizi kontrol edin veya daha sonra tekrar deneyin.");
            }

            return Ok(result);
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken(RefreshTokenRequestDto dto)
        {
            var response = await _authService.RefreshTokenAsync(dto);

                if (response == null)
                return Unauthorized("Geçersiz veya süresi dolmuş refresh token.");

            return Ok(response);
        }

        [HttpPost("revoke")]
        public async Task<IActionResult> RevokeToken(RevokeTokenRequestDto dto)
        {
            var result = await _authService.RevokeTokenAsync(dto);

            if (!result)
                return BadRequest("Refresh token bulunamadı veya zaten iptal edilmiş.");

            return NoContent();
        }

    }
}
