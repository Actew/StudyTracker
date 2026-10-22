public class AuthResponseDto
{

    public DateTime ExpiresAt { get; set; }

    public UserDto User { get; set; }

    public string AccessToken { get; set; } = null!;
    public string RefreshToken { get; set; } = null!;
}