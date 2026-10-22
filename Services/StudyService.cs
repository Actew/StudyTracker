using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;

namespace StudyTracker.API.Services;

public class StudyService : IStudyService
{
    private readonly AppDbContext _context;

    public StudyService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<StudyDto?> GetStudyByIdAsync(
        int id,
        int userId)
    {
        return await _context.Studies
            .Where(study =>
                study.Id == id &&
                study.UserId == userId)
            .Select(study => new StudyDto
            {
                Id = study.Id,
                Title = study.Title,
                Description = study.Description,
                TargetMinutes = study.TargetMinutes,
                IsCompleted = study.IsCompleted,
                CategoryName = study.Category.CategoryName
            })
            .FirstOrDefaultAsync();
    }

    public async Task<PagedResult<StudyDto>> GetAllStudiesAsync(
        int userId,
        StudyQueryParams queryParams)
    {
        var query = _context.Studies
            .AsNoTrackeing()
            .Where(s => s.UserId == userId);




        query = ApplyFilters(query, parameters);

        var totalCount = await query.CountAsync();

        query = ApplySorting(query, parameters);

        var items = await query
            .Skip((Parameters.PageNumber - 1) * parameters.PageSize)
            .Take(parameters.PageSize)
            .Select(s => new StudyDto)
            {
            Id = s.Id,
            Title = s.Title,
            Description = s.Description,
            TargetMinutes = s.TargetMinutes,
            IsCompleted = s.IsCompleted,
            CategoryName = s.Category.CategoryName
        })
        .ToListAsync();



        return new PagedResult<StudyDto>
        {
            Items = items,
            PageNumber = parameters.PageNumber,
            PageSize = parameters.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)(Math.Ceiling(
            totalcount / (double)paramaters.PageSize)
        };


    public Task<Study?> CreateStudyAsync(
        CreateStudyDto dto,
        int userId)
    {
        throw new NotImplementedException();
    }

    public Task<bool> UpdateStudyAsync(
        int id,
        UpdateStudyDto dto,
        int userId)
    {
        throw new NotImplementedException();
    }

    public Task<bool> DeleteStudyAsync(
        int id,
        int userId)
    {
        throw new NotImplementedException();
    }

    public Task<IEnumerable<StudyDto>> GetStudiesByCategoryAsync(
        int categoryId,
        int userId)
    {
        throw new NotImplementedException();
    }

    public Task<List<StudyDto>> GetStudiesByCompletedAsync(
        bool isCompleted,
        int userId)
    {
        throw new NotImplementedException();
    }

    public Task<StudyStatsDto> GetStatsAsync(int userId)
    {
        throw new NotImplementedException();
    }

    public Task<DateRangeStatsDto> GetDateRangeStatsAsync(
        DateTime startDate,
        DateTime endDate,
        int userId)
    {
        throw new NotImplementedException();
    }

    public Task<List<CategoryStatsDto>> GetCategoryStatsAsync(
        int userId)
    {
        throw new NotImplementedException();
    }
}