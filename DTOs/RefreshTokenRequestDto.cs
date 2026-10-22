using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    public class RefreshTokenRequestDto
    {
        [Required]
        public string RefreshToken { get; set; } = string.Empty;
    }
}