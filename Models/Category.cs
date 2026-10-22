using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.Models
{
    public class Category
    {
        public int Id { get; set; }


        [StringLength(50)]
        public string CategoryName { get; set; } = string.Empty;

        [StringLength(200)]
        public string CategoryDescription { get; set; } = string.Empty;

        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        public DateTime UpdateTime { get; set; } = DateTime.UtcNow;

        public int UserId { get; set; }

        public User User { get; set; } = null!;

    }
}
