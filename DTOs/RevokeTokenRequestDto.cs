using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    public class RevokeTokenRequestDto
    {
        [Required]
        public string RefreshToken { get; set; } = string.Empty;
    }
}