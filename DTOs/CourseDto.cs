using System.ComponentModel.DataAnnotations;
namespace StudyTracker.API.DTOs;

public sealed class CreateCourseDto
{
    [Required, StringLength(100)]
    public string Title { get; set; } = string.Empty;
    [StringLength(500)]
    public string? Description { get; set; }
    [Range(1, 1440)]
    public int TargetMinutes { get; set; } = 60;
    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }
}

public sealed record CourseDto(int Id, string Title, string? Description,
    int TargetMinutes, int CategoryId, int TotalFocusedMinutes, bool IsCompleted = false);

public sealed class CreateCourseSessionDto
{
    [Range(1, int.MaxValue)]
    public int CourseId { get; set; }
    [Range(1, 1440)]
    public int FocusedMinutes { get; set; }
}

public sealed record CourseSessionDto(int Id, int CourseId, string CourseTitle,
    int FocusedMinutes, DateTime SessionDate);
