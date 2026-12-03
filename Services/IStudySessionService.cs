using StudyTracker.API.DTOs;

namespace StudyTracker.API.Services;

public interface IStudySessionService
{
    Task<IEnumerable<StudySessionDto>> GetPageAsync(
        int userId, int page, int pageSize, CancellationToken ct = default);

    Task<StudySessionDto?> GetSessionByIdAsync(int id, int userId);

    Task<StudySessionDto?> CreateSessionAsync(
        CreateStudySessionDto dto,
        int userId);

    Task<bool> DeleteSessionAsync(int id, int userId);

    Task<IEnumerable<DeletedStudySessionDto>> GetDeletedPageAsync(
        int userId, int page, int pageSize, CancellationToken ct = default);

    Task<bool> RestoreSessionAsync(int id, int userId);
}
