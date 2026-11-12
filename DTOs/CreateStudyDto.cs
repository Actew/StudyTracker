using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class CreateStudyDto
    {
        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        [Range(1, 1440)]
        public int TargetMinutes { get; set; }

        [Range(1, int.MaxValue)]
        public int CategoryId { get; set; }
    }
}