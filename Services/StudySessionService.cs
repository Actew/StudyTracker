using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;

namespace StudyTracker.API.Services;

public class StudySessionService : IStudySessionService
{
    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;

    public StudySessionService(AppDbContext context, TimeProvider? timeProvider = null)
    {
        _context = context;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    private IQueryable<StudySessionDto> Query(int userId) => _context.StudySessions.AsNoTracking()
        .Where(s => s.UserId == userId)
        .OrderByDescending(s => s.SessionDate).ThenByDescending(s => s.Id)
        .Select(s => new StudySessionDto
        {
            Id = s.Id,
            StudyId = s.StudyId,
            StudyTitle = s.Study.Title,
            FocusedMinutes = s.FocusedMinutes,
            SessionDate = s.SessionDate
        });

    public async Task<IEnumerable<StudySessionDto>> GetAllSessionsAsync(int userId) =>
        await Query(userId).ToListAsync();

    public async Task<IEnumerable<StudySessionDto>> GetPageAsync(
        int userId, int page, int pageSize, CancellationToken ct = default) =>
        await Query(userId).Skip(PaginationLimits.Offset(page, pageSize)).Take(pageSize).ToListAsync(ct);

    public async Task<StudySessionDto?> GetSessionByIdAsync(int id, int userId)
    {
        return await _context.StudySessions
            .Where(s => s.Id == id && s.UserId == userId)
            .Select(s => new StudySessionDto
            {
                Id = s.Id,
                StudyId = s.StudyId,
                StudyTitle = s.Study.Title,
                FocusedMinutes = s.FocusedMinutes,
                SessionDate = s.SessionDate
            })
            .FirstOrDefaultAsync();
    }

    public async Task<StudySessionDto?> CreateSessionAsync(
        CreateStudySessionDto dto,
        int userId)
    {
        var study = await _context.Studies
            .FirstOrDefaultAsync(
                s => s.Id == dto.StudyId &&
                     s.UserId == userId &&
                     !s.IsArchived);

        if (study == null)
            return null;

        var session = new StudySession
        {
            StudyId = dto.StudyId,
            FocusedMinutes = dto.FocusedMinutes,
            SessionDate = _timeProvider.GetUtcNow().UtcDateTime,
            UserId = userId
        };

        _context.StudySessions.Add(session);

        await _context.SaveChangesAsync();

        return new StudySessionDto
        {
            Id = session.Id,
            StudyId = session.StudyId,
            StudyTitle = study.Title,
            FocusedMinutes = session.FocusedMinutes,
            SessionDate = session.SessionDate
        };
    }

    public async Task<bool> DeleteSessionAsync(int id, int userId)
    {
        var session = await _context.StudySessions
            .FirstOrDefaultAsync(
                s => s.Id == id &&
                     s.UserId == userId);

        if (session == null)
            return false;

        _context.StudySessions.Remove(session);

        await _context.SaveChangesAsync();

        return true;
    }
}
