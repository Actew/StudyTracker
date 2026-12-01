using System.ComponentModel.DataAnnotations;

namespace StudyTracker.API.DTOs;

public class PaginationParams
{
    private const int MaxPageSize = 50;

    [Range(1, PaginationLimits.MaxPage)]
    public int PageNumber { get; set; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = 10;
}
