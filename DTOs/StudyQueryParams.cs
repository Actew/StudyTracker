namespace StudyTracker.API.DTOs
{
    public class StudyQueryParams : PaginationParams
    {
        public bool? IsCompleted { get; set; }
        public bool IsArchived { get; set; }
        public int? CategoryId { get; set; }
        public string? Search { get; set; }
        public string? SortBy { get; set; }

        public string? SortDirection { get; set; }


    }
}
