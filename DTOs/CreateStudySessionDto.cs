using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    public class CreateStudySessionDto
    {
        [Range(1, int.MaxValue)]
        public int StudyId { get; set; }

        [Range(1, 1440)]
        public int FocusedMinutes { get; set; }
    }
}