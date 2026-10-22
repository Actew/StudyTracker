using System.ComponentModel.DataAnnotations;

public class UpdateStudyDto
{
    [Required]
    [StringLength(100)]
    public string Title { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(1, 1440)]
    public int TargetMinutes { get; set; }

    public bool IsCompleted { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Range(0, 1440)]
    public int FocusedMinutes { get; set; }
}