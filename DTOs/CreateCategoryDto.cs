using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    public class CreateCategoryDto
    {
        [Required]
        [StringLength(50)]
        public string CategoryName { get; set; } = string.Empty;

        [StringLength(100)]
        public string? CategoryDescription { get; set; }
    }
}