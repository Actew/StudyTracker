using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
namespace StudyTracker.API.Services;

public sealed class HistoryService(AppDbContext db) : IHistoryService
{
    public async Task<List<HistoryEntryDto>> GetPageAsync(
        int userId, HistorySubject? subject, int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.History.AsNoTracking().Where(h => h.UserId == userId);
        if (subject is { } value) query = query.Where(h => h.Subject == value);

        var entries = await query
            .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id)
            .Skip(PaginationLimits.Offset(page, pageSize)).Take(pageSize)
            .ToListAsync(ct);

        return entries
            .Select(h => new HistoryEntryDto(h.Id, h.Subject.ToString(), h.Action.ToString(), h.Title, h.Minutes, h.CreatedAt))
            .ToList();
    }
}
