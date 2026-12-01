namespace StudyTracker.API.DTOs;

public static class PaginationLimits
{
    public const int MaxPage = 1_000_000;
    public const int MaxPageSize = 100;

    public static int Offset(int page, int pageSize)
    {
        if (page < 1 || page > MaxPage) throw new ArgumentOutOfRangeException(nameof(page));
        if (pageSize < 1 || pageSize > MaxPageSize) throw new ArgumentOutOfRangeException(nameof(pageSize));
        return checked((page - 1) * pageSize);
    }
}
