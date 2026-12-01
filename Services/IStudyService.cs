using StudyTracker.API.DTOs;

namespace StudyTracker.API.Services;

public interface IStudyService
{
    Task<PagedResult<StudyDto>> GetAllStudiesAsync(int userId, StudyQueryParams queryParams);

    Task<StudyDto?> GetStudyByIdAsync(int id, int userId, CancellationToken ct = default);

    Task<StudyDto?> CreateStudyAsync(CreateStudyDto dto, int userId, CancellationToken ct = default);

    Task<StudyUpdateResult> UpdateStudyAsync(int id, UpdateStudyDto dto, int userId);

    Task<bool> DeleteStudyAsync(int id, int userId);

    Task<bool> RestoreStudyAsync(int id, int userId);

    Task<StudyStatsDto> GetStatsAsync(int userId);

    Task<DateRangeStatsDto> GetPeriodStatsAsync(int userId, ReportingPeriod period,
        string timeZoneId, CancellationToken ct = default);

    Task<List<CategoryStatsDto>> GetCategoryStatsAsync(int userId);
}
