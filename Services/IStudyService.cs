using StudyTracker.API.DTOs;
using StudyTracker.API.Models;

namespace StudyTracker.API.Services;

public interface IStudyService
{
    Task<PagedResult<StudyDto>> GetAllStudiesAsync(int userId, StudyQueryParams queryParams);

    Task<StudyDto?> GetStudyByIdAsync(int id, int userId);

    Task<Study?> CreateStudyAsync(CreateStudyDto dto, int userId);

    Task<bool> UpdateStudyAsync(int id, UpdateStudyDto dto, int userId);

    Task<bool> DeleteStudyAsync(int id, int userId);

    Task<bool> RestoreStudyAsync(int id, int userId);

    Task<IEnumerable<StudyDto>> GetStudiesByCategoryAsync(
        int categoryId,
        int userId);

    Task<List<StudyDto>> GetStudiesByCompletedAsync(
        bool isCompleted,
        int userId);

    Task<StudyStatsDto> GetStatsAsync(int userId);

    Task<DateRangeStatsDto> GetDateRangeStatsAsync(
        DateTime startDate,
        DateTime endDate,
        int userId);

    Task<List<CategoryStatsDto>> GetCategoryStatsAsync(int userId);
}
