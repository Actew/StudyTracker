using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;

namespace StudyTracker.API.Services;

public class StudyService : IStudyService
{
    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;

    public StudyService(AppDbContext context, TimeProvider? timeProvider = null)
    {
        _context = context;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<StudyDto?> GetStudyByIdAsync(
        int id,
        int userId,
        CancellationToken ct = default)
    {
        var query = _context.Studies
            .AsNoTracking()
            .Where(study =>
                study.Id == id &&
                study.UserId == userId &&
                !study.IsArchived);

        return await ProjectToStudyDto(query)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<PagedResult<StudyDto>> GetAllStudiesAsync(
        int userId,
        StudyQueryParams queryParams)
    {
        var query = _context.Studies
            .AsNoTracking()
            .Where(s => s.UserId == userId &&
                s.IsArchived == queryParams.IsArchived);

        query = ApplyFilters(query, queryParams);

        var totalCount = await query.CountAsync();

        query = ApplySorting(query, queryParams);

        var pagedQuery = query
            .Skip(PaginationLimits.Offset(queryParams.PageNumber, queryParams.PageSize))
            .Take(queryParams.PageSize);

        var items = await ProjectToStudyDto(pagedQuery)
            .ToListAsync();

        return new PagedResult<StudyDto>
        {
            Items = items,
            PageNumber = queryParams.PageNumber,
            PageSize = queryParams.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(
                totalCount / (double)queryParams.PageSize)
        };
    }

    private static IQueryable<Study> ApplyFilters(
        IQueryable<Study> query,
        StudyQueryParams queryParams)
    {
        if (queryParams.IsCompleted.HasValue)
        {
            query = query.Where(s =>
                s.IsCompleted == queryParams.IsCompleted.Value);
        }

        if (queryParams.CategoryId.HasValue)
        {
            query = query.Where(s =>
                s.CategoryId == queryParams.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(queryParams.Search))
        {
            var searchPattern = $"%{queryParams.Search.Trim()}%";

            query = query.Where(s =>
                EF.Functions.ILike(s.Title, searchPattern) ||
                (s.Description != null &&
                 EF.Functions.ILike(s.Description, searchPattern)));
        }

        return query;
    }

    private static IQueryable<StudyDto> ProjectToStudyDto(
        IQueryable<Study> query)
    {
        return query.Select(study => new StudyDto
        {
            Id = study.Id,
            Title = study.Title,
            Description = study.Description,
            TargetMinutes = study.TargetMinutes,
            IsCompleted = study.IsCompleted,
            IsArchived = study.IsArchived,
            CategoryName = study.Category.CategoryName,
            CategoryId = study.CategoryId,
            TotalFocusedMinutes = study.Sessions
                .Where(session => session.UserId == study.UserId)
                .Sum(session => (int?)session.FocusedMinutes) ?? 0
        });
    }

    private static IQueryable<Study> ApplySorting(
        IQueryable<Study> query,
        StudyQueryParams queryParams)
    {
        var sortBy = queryParams.SortBy?
            .Trim()
            .ToLowerInvariant();

        var descending = string.Equals(
            queryParams.SortDirection,
            "desc",
            StringComparison.OrdinalIgnoreCase);

        return (sortBy, descending) switch
        {
            ("title", false) => query
                .OrderBy(s => s.Title)
                .ThenBy(s => s.Id),
            ("title", true) => query
                .OrderByDescending(s => s.Title)
                .ThenBy(s => s.Id),
            ("targetminutes", false) => query
                .OrderBy(s => s.TargetMinutes)
                .ThenBy(s => s.Id),
            ("targetminutes", true) => query
                .OrderByDescending(s => s.TargetMinutes)
                .ThenBy(s => s.Id),
            ("iscompleted", false) => query
                .OrderBy(s => s.IsCompleted)
                .ThenBy(s => s.Id),
            ("iscompleted", true) => query
                .OrderByDescending(s => s.IsCompleted)
                .ThenBy(s => s.Id),
            ("category", false) => query
                .OrderBy(s => s.Category.CategoryName)
                .ThenBy(s => s.Id),
            ("category", true) => query
                .OrderByDescending(s => s.Category.CategoryName)
                .ThenBy(s => s.Id),
            ("createdat", false) => query
                .OrderBy(s => s.CreatedAt)
                .ThenBy(s => s.Id),
            _ => query
                .OrderByDescending(s => s.CreatedAt)
                .ThenBy(s => s.Id)
        };
    }

    public async Task<StudyDto?> CreateStudyAsync(
        CreateStudyDto dto,
        int userId,
        CancellationToken ct = default)
    {
        var categoryExists = await _context.Categories
            .AnyAsync(c =>
                c.Id == dto.CategoryId &&
                c.UserId == userId, ct);

        if (!categoryExists)
        {
            return null;
        }

        var study = new Study
        {
            Title = dto.Title,
            Description = dto.Description,
            TargetMinutes = dto.TargetMinutes,
            IsCompleted = false,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
            CategoryId = dto.CategoryId,
            UserId = userId
        };

        _context.Studies.Add(study);
        var history = _context.History.Add(HistoryEntry.Create(
            userId, HistorySubject.Study, HistoryAction.Created, study.Title, study.CreatedAt)).Entity;
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (CategoryConstraint.IsReferenceViolation(ex))
        {
            _context.Entry(study).State = EntityState.Detached;
            _context.Entry(history).State = EntityState.Detached;
            return null;
        }

        return await GetStudyByIdAsync(study.Id, userId, ct);
    }

    public async Task<StudyUpdateResult> UpdateStudyAsync(
        int id,
        UpdateStudyDto dto,
        int userId)
    {
        var study = await _context.Studies
            .FirstOrDefaultAsync(s =>
                s.Id == id &&
                s.UserId == userId &&
                !s.IsArchived);

        if (study == null)
        {
            return StudyUpdateResult.NotFound;
        }

        var categoryExists = await _context.Categories
            .AnyAsync(c =>
                c.Id == dto.CategoryId &&
                c.UserId == userId);

        if (!categoryExists)
        {
            return StudyUpdateResult.InvalidCategory;
        }

        // Saving without changes is not recorded; marking a study as done is recorded as completed.
        var changed = study.Title != dto.Title || study.Description != dto.Description ||
            study.TargetMinutes != dto.TargetMinutes || study.IsCompleted != dto.IsCompleted ||
            study.CategoryId != dto.CategoryId;
        var action = dto.IsCompleted && !study.IsCompleted ? HistoryAction.Completed : HistoryAction.Updated;
        var history = changed
            ? _context.History.Add(HistoryEntry.Create(
                userId, HistorySubject.Study, action, dto.Title, _timeProvider.GetUtcNow().UtcDateTime)).Entity
            : null;

        study.Title = dto.Title;
        study.Description = dto.Description;
        study.TargetMinutes = dto.TargetMinutes;
        study.IsCompleted = dto.IsCompleted;
        study.CategoryId = dto.CategoryId;

        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (CategoryConstraint.IsReferenceViolation(ex))
        {
            _context.Entry(study).State = EntityState.Unchanged;
            if (history is not null) _context.Entry(history).State = EntityState.Detached;
            return StudyUpdateResult.InvalidCategory;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.Entry(study).State = EntityState.Detached;
            if (history is not null) _context.Entry(history).State = EntityState.Detached;
            return StudyUpdateResult.NotFound;
        }
        return StudyUpdateResult.Updated;
    }

    public async Task<bool> DeleteStudyAsync(
        int id,
        int userId)
    {
        var study = await _context.Studies
            .FirstOrDefaultAsync(s =>
                s.Id == id &&
                s.UserId == userId);

        if (study == null)
        {
            return false;
        }

        // Keep the study and its sessions so the operation is reversible.
        // Archiving again is allowed but not recorded twice.
        if (!study.IsArchived)
        {
            study.IsArchived = true;
            _context.History.Add(HistoryEntry.Create(
                userId, HistorySubject.Study, HistoryAction.Archived, study.Title, _timeProvider.GetUtcNow().UtcDateTime));
        }
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> RestoreStudyAsync(int id, int userId)
    {
        var study = await _context.Studies
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);

        if (study == null)
        {
            return false;
        }

        if (study.IsArchived)
        {
            study.IsArchived = false;
            _context.History.Add(HistoryEntry.Create(
                userId, HistorySubject.Study, HistoryAction.Restored, study.Title, _timeProvider.GetUtcNow().UtcDateTime));
        }
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<StudyStatsDto> GetStatsAsync(int userId)
    {
        // Historical statistics include archived studies and their sessions.
        var studyTotals = await _context.Studies
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .GroupBy(s => 1)
            .Select(group => new
            {
                TotalStudies = group.Count(),
                CompletedStudies = group.Count(s => s.IsCompleted),
                TotalTargetMinutes = group.Sum(s => s.TargetMinutes)
            })
            .FirstOrDefaultAsync();

        var totalFocusedMinutes = await _context.StudySessions
            .AsNoTracking()
            .Where(session => session.UserId == userId)
            .SumAsync(session => (int?)session.FocusedMinutes) ?? 0;

        var totalStudies = studyTotals?.TotalStudies ?? 0;
        var completedStudies = studyTotals?.CompletedStudies ?? 0;
        var totalTargetMinutes = studyTotals?.TotalTargetMinutes ?? 0;

        return new StudyStatsDto
        {
            TotalStudies = totalStudies,
            CompletedStudies = completedStudies,
            PendingStudies = totalStudies - completedStudies,
            TotalTargetMinutes = totalTargetMinutes,
            FocusedMinutes = totalFocusedMinutes,
            TotalFocusedMinutes = totalFocusedMinutes,
            FocusRate = CalculateFocusRate(
                totalFocusedMinutes,
                totalTargetMinutes)
        };
    }

    public Task<DateRangeStatsDto> GetPeriodStatsAsync(int userId, ReportingPeriod period,
        string timeZoneId, CancellationToken ct = default) =>
        GetWindowStatsAsync(ReportingCalendar.Current(_timeProvider.GetUtcNow(), timeZoneId, period), userId, ct);

    private async Task<DateRangeStatsDto> GetWindowStatsAsync(ReportingWindow window, int userId,
        CancellationToken ct = default)
    {
        var rangeStart = window.StartUtc;
        var rangeEndExclusive = window.EndUtcExclusive;
        var sessionTotals = await _context.StudySessions
            .AsNoTracking()
            .Where(session =>
                session.UserId == userId &&
                session.SessionDate >= rangeStart &&
                session.SessionDate < rangeEndExclusive)
            .GroupBy(session => 1)
            .Select(group => new
            {
                TotalSessions = group.Count(),
                TotalFocusedMinutes = group.Sum(
                    session => session.FocusedMinutes),
                TotalStudies = group
                    .Select(session => session.StudyId)
                    .Distinct()
                    .Count()
            })
            .FirstOrDefaultAsync(ct);

        var totalTargetMinutes = await _context.Studies
            .AsNoTracking()
            .Where(study =>
                study.UserId == userId &&
                study.Sessions.Any(session =>
                    session.UserId == userId &&
                    session.SessionDate >= rangeStart &&
                    session.SessionDate < rangeEndExclusive))
            .SumAsync(study => (int?)study.TargetMinutes, ct) ?? 0;

        var totalFocusedMinutes =
            sessionTotals?.TotalFocusedMinutes ?? 0;

        return new DateRangeStatsDto
        {
            TotalSessions = sessionTotals?.TotalSessions ?? 0,
            TotalFocusedMinutes = totalFocusedMinutes,
            TotalStudies = sessionTotals?.TotalStudies ?? 0,
            TotalTargetMinutes = totalTargetMinutes,
            TimeZoneId = window.TimeZoneId,
            PeriodStartUtc = window.StartUtc,
            PeriodEndUtcExclusive = window.EndUtcExclusive,
            FocusRate = CalculateFocusRate(
                totalFocusedMinutes,
                totalTargetMinutes)
        };
    }

    public async Task<List<CategoryStatsDto>> GetCategoryStatsAsync(
        int userId)
    {
        return await _context.Categories
            .AsNoTracking()
            .Where(category => category.UserId == userId)
            .OrderBy(category => category.CategoryName)
            .Select(category => new CategoryStatsDto
            {
                CategoryId = category.Id,
                CategoryName = category.CategoryName,
                TotalStudies = _context.Studies.Count(study =>
                    study.UserId == userId &&
                    study.CategoryId == category.Id),
                TotalTargetMinutes = _context.Studies
                    .Where(study =>
                        study.UserId == userId &&
                        study.CategoryId == category.Id)
                    .Sum(study => (int?)study.TargetMinutes) ?? 0,
                TotalFocusedMinutes = _context.StudySessions
                    .Where(session =>
                        session.UserId == userId &&
                        session.Study.CategoryId == category.Id)
                    .Sum(session => (int?)session.FocusedMinutes) ?? 0
            })
            .ToListAsync();
    }

    private static double CalculateFocusRate(
        int focusedMinutes,
        int targetMinutes)
    {
        if (targetMinutes <= 0)
        {
            return 0;
        }

        return Math.Round(
            focusedMinutes / (double)targetMinutes * 100,
            2);
    }
}
