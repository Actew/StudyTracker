using System.ComponentModel.DataAnnotations;
using StudyTracker.API.Validation;

namespace StudyTracker.API.DTOs;

public class CreateCategoryDto
{
    [Required]
    [StringLength(CategoryLimits.Name)]
    public string CategoryName { get; set; } = string.Empty;

    [StringLength(CategoryLimits.Description)]
    public string? CategoryDescription { get; set; }
}
