using StudyTracker.API.Models;

namespace StudyTracker.API.Models
{
    public class Study
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public int TargetMinutes { get; set; }

        public bool IsCompleted { get; set; }

        public bool IsArchived { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int CategoryId { get; set; }

        public Category Category { get; set; } = null!;

        public ICollection<StudySession> Sessions { get; set; }
            = new List<StudySession>();

        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }
}
