using StudyTracker.API.DTOs;
using Microsoft.Extensions.Configuration;

namespace StudyTracker.API.Services
{
    public interface IAuthService
    {
        Task<AuthResponseDto?> RegisterAsync(RegisterDto dto);

        Task<AuthResponseDto?> LoginAsync(LoginDto dto);

        Task<AuthResponseDto?> RefreshTokenAsync(RefreshTokenRequestDto dto);
        Task<bool> RevokeTokenAsync(RevokeTokenRequestDto dto);

    }
}
