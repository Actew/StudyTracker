using System.Text.Json.Serialization;

public class AuthResponseDto
{

    public DateTime ExpiresAt { get; set; }

    public required UserDto User { get; set; }

    public string AccessToken { get; set; } = null!;

    [JsonIgnore]
    public string RefreshToken { get; set; } = null!;

    [JsonIgnore]
    public DateTime RefreshTokenExpiresAt { get; set; }
}