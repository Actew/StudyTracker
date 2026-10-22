using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs
{
    public class StudyStatsDto
    {
        public int TotalStudies { get; set; }
        public int CompletedStudies { get; set; }
        public int PendingStudies { get; set; }
        public int TotalTargetMinutes { get; set; }
        [Range(0, 1440)]

        public int FocusedMinutes { get; set; }
        public int TotalFocusedMinutes { get; set; }

        public double FocusRate { get; set; }
    }
}
