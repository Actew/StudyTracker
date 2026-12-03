namespace StudyTracker.API.Models;

public class StudySession
{
    public int Id { get; set; }

    public int StudyId { get; set; }

    public int FocusedMinutes { get; set; }

    public DateTime SessionDate { get; set; } = DateTime.UtcNow;

    public DateTime? DeletedAt { get; set; }

    public Study Study { get; set; } = null!;

    public int UserId { get; set; }

    public User User { get; set; } = null!;
}
