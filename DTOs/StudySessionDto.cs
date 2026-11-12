namespace StudyTracker.API.DTOs;

public class StudySessionDto
{
    public int Id { get; set; }

    public int StudyId { get; set; }

    public string StudyTitle { get; set; } = string.Empty;

    public int FocusedMinutes { get; set; }

    public DateTime SessionDate { get; set; }
}
