using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
namespace StudyTracker.API.Services;

public interface IHistoryService
{
    Task<List<HistoryEntryDto>> GetPageAsync(
        int userId, HistorySubject? subject, int page, int pageSize, CancellationToken ct = default);
}
