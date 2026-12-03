namespace StudyTracker.API.DTOs;

public class DeletedStudySessionDto : StudySessionDto
{
    public DateTime DeletedAt { get; set; }
}
