namespace StudyTracker.API.Models;

using System.ComponentModel.DataAnnotations;

public class User
{
    public int Id { get; set; }

    [Required]
    [StringLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(100)]
    public string Email { get; set; } = string.Empty;
    [Required]
    [StringLength(100)]
    public string NormalizedEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(500)]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;


    public ICollection<Study> Studies { get; set; } = new List<Study>();
    public ICollection<Category> Categories { get; set; } = new List<Category>();
    public ICollection<StudySession> StudySessions { get; set; } = new List<StudySession>();

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndAt { get; set; }

}
