using StudyTracker.API.DTOs;

public interface IStudySessionService
{
    Task<IEnumerable<StudySessionDto>> GetAllSessionsAsync(int userId);

    Task<StudySessionDto?> GetSessionByIdAsync(int id, int userId);

    Task<StudySessionDto?> CreateSessionAsync(
        CreateStudySessionDto dto,
        int userId);

    Task<bool> DeleteSessionAsync(int id, int userId);
}