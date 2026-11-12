using System.ComponentModel.DataAnnotations;
using StudyTracker.API.Validation;

namespace StudyTracker.API.Models;

public class Category
{
    public int Id { get; set; }

    [StringLength(CategoryLimits.Name)]
    public string CategoryName { get; set; } = string.Empty;

    [StringLength(CategoryLimits.Description)]
    public string CategoryDescription { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime UpdateTime { get; set; } = DateTime.UtcNow;

    public int UserId { get; set; }

    public User User { get; set; } = null!;

}
