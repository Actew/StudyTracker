using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
namespace StudyTracker.API.Services;

// The public Course resource uses the existing Study aggregate and foreign keys.
// Session minutes are always calculated from the session records.
public sealed class CourseService(AppDbContext db)
{
    private IQueryable<CourseDto> Query(int userId, int? id = null) => db.Studies.AsNoTracking()
        .Where(s => s.UserId == userId && !s.IsArchived && (!id.HasValue || s.Id == id.Value))
        .OrderBy(s => s.Id)
        .Select(s => new CourseDto(s.Id, s.Title, s.Description, s.TargetMinutes,
            s.CategoryId, s.Sessions.Where(x => x.UserId == userId)
                .Sum(x => (int?)x.FocusedMinutes) ?? 0));

    public Task<List<CourseDto>> ListAsync(int userId, int page, int pageSize,
        CancellationToken ct) => Query(userId)
        .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

    public Task<CourseDto?> FindAsync(int id, int userId, CancellationToken ct) =>
        Query(userId, id).SingleOrDefaultAsync(ct);

    public async Task<CourseDto?> CreateAsync(CreateCourseDto dto, int userId,
        CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == dto.CategoryId && c.UserId == userId, ct))
            return null;
        var study = new Study
        {
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim(),
            TargetMinutes = dto.TargetMinutes,
            CategoryId = dto.CategoryId,
            UserId = userId
        };
        db.Studies.Add(study);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (CategoryConstraint.IsReferenceViolation(ex))
        {
            db.Entry(study).State = EntityState.Detached;
            return null;
        }
        return new CourseDto(study.Id, study.Title, study.Description,
            study.TargetMinutes, study.CategoryId, 0);
    }
}
