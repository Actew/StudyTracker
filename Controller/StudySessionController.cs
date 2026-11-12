using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;

namespace StudyTracker.API.Controller
{
    [Authorize]
    [ApiExplorerSettings(IgnoreApi = true)]
[Route("api/[controller]")]
    [ApiController]
    public class StudySessionController : ControllerBase
    {
        private readonly IStudySessionService _studySessionService;
        private readonly ICurrentUserService _currentUserService;

        public StudySessionController(
            IStudySessionService studySessionService,
            ICurrentUserService currentUserService)
        {
            _studySessionService = studySessionService;
            _currentUserService = currentUserService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllSessions()
        {
            var userId = _currentUserService.UserId;

            var sessions =
                await _studySessionService.GetAllSessionsAsync(userId);

            return Ok(sessions);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetSession(int id)
        {
            var userId = _currentUserService.UserId;

            var session =
                await _studySessionService.GetSessionByIdAsync(id, userId);

            if (session == null)
                return NotFound();

            return Ok(session);
        }

        [HttpPost]
        public async Task<IActionResult> CreateSession(
            CreateStudySessionDto dto)
        {
            var userId = _currentUserService.UserId;

            var createdSession =
                await _studySessionService.CreateSessionAsync(dto, userId);

            if (createdSession == null)
                return BadRequest("Study bulunamadı.");

            return CreatedAtAction(
                nameof(GetSession),
                new { id = createdSession.Id },
                createdSession);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteSession(int id)
        {
            var userId = _currentUserService.UserId;

            var deleted =
                await _studySessionService.DeleteSessionAsync(id, userId);

            if (!deleted)
                return NotFound();

            return NoContent();
        }
    }
}