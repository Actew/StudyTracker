using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
namespace StudyTracker.API.Services;

// The public Course resource uses the existing Study aggregate and foreign keys.
// Session minutes are always calculated from the session records.
public sealed class CourseService(AppDbContext db, IStudyService studies)
{
    private IQueryable<CourseDto> Query(int userId, int? id = null) => db.Studies.AsNoTracking()
        .Where(s => s.UserId == userId && !s.IsArchived && (!id.HasValue || s.Id == id.Value))
        .OrderBy(s => s.Id)
        .Select(s => new CourseDto(s.Id, s.Title, s.Description, s.TargetMinutes,
            s.CategoryId, s.Sessions.Where(x => x.UserId == userId)
                .Sum(x => (int?)x.FocusedMinutes) ?? 0, s.IsCompleted));

    public Task<List<CourseDto>> ListAsync(int userId, int page, int pageSize,
        CancellationToken ct) => Query(userId)
        .Skip(PaginationLimits.Offset(page, pageSize)).Take(pageSize).ToListAsync(ct);

    public Task<CourseDto?> FindAsync(int id, int userId, CancellationToken ct) =>
        Query(userId, id).SingleOrDefaultAsync(ct);

    public async Task<CourseDto?> CreateAsync(CreateCourseDto dto, int userId,
        CancellationToken ct)
    {
        var study = await studies.CreateStudyAsync(new CreateStudyDto
        {
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim(),
            TargetMinutes = dto.TargetMinutes,
            CategoryId = dto.CategoryId
        }, userId, ct);
        return study is null ? null : new CourseDto(study.Id, study.Title, study.Description,
            study.TargetMinutes, study.CategoryId, study.TotalFocusedMinutes, study.IsCompleted);
    }
}
