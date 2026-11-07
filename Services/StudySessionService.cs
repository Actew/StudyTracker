using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;

namespace StudyTracker.API.Services
{
    public class StudySessionService : IStudySessionService
    {
        private readonly AppDbContext _context;

        public StudySessionService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<StudySessionDto>> GetAllSessionsAsync(int userId)
        {
            return await _context.StudySessions
                .Where(s => s.UserId == userId)
                .Select(s => new StudySessionDto
                {
                    Id = s.Id,
                    StudyId = s.StudyId,
                    StudyTitle = s.Study.Title,
                    FocusedMinutes = s.FocusedMinutes,
                    SessionDate = s.SessionDate
                })
                .ToListAsync();
        }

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
                SessionDate = DateTime.UtcNow,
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
}
