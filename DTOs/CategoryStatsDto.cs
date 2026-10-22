namespace StudyTracker.API.DTOs
{
    public class CategoryStatsDto
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;

        public int TotalStudies { get; set; }
        public int TotalTargetMinutes { get; set; }
        public int TotalFocusedMinutes { get; set; }
    }
}
