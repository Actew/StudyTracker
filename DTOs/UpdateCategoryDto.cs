using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    public class UpdateCategoryDto
    {
        [Required]
        [StringLength(50)]
        public string CategoryName { get; set; } = string.Empty;

        [StringLength(200)]
        public string? CategoryDescription { get; set; }
    }
}