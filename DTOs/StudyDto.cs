using StudyTracker.API.Models;

namespace StudyTracker.API.DTOs
{
    public class StudyDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int TargetMinutes { get; set; }
        public bool IsCompleted { get; set; }

        public bool IsArchived { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public Category Category { get; set; } = null!;

    }
}
