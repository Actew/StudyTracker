using StudyTracker.API.DTOs;

namespace StudyTracker.API.Services;

public interface IStudySessionService
{
    Task<IEnumerable<StudySessionDto>> GetAllSessionsAsync(int userId);

    Task<IEnumerable<StudySessionDto>> GetPageAsync(
        int userId, int page, int pageSize, CancellationToken ct = default);

    Task<StudySessionDto?> GetSessionByIdAsync(int id, int userId);

    Task<StudySessionDto?> CreateSessionAsync(
        CreateStudySessionDto dto,
        int userId);

    Task<bool> DeleteSessionAsync(int id, int userId);
}
