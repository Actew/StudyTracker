using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;

namespace StudyTracker.API.Controllers;

[Authorize]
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
    [ProducesResponseType(typeof(IEnumerable<StudySessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<StudySessionDto>>> GetAllSessions(
        [FromQuery, Range(1, PaginationLimits.MaxPage)] int? page = null,
        [FromQuery, Range(1, PaginationLimits.MaxPageSize)] int? pageSize = null,
        CancellationToken ct = default)
    {
        var userId = _currentUserService.UserId;

        var sessions =
            page.HasValue || pageSize.HasValue
                ? await _studySessionService.GetPageAsync(userId, page ?? 1, pageSize ?? 20, ct)
                : await _studySessionService.GetAllSessionsAsync(userId);

        return Ok(sessions);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(StudySessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudySessionDto>> GetSession(int id)
    {
        var userId = _currentUserService.UserId;

        var session =
            await _studySessionService.GetSessionByIdAsync(id, userId);

        if (session == null)
            return Problem(statusCode: 404, title: "Çalışma oturumu bulunamadı.");

        return Ok(session);
    }

    [HttpPost]
    [ProducesResponseType(typeof(StudySessionDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<StudySessionDto>> CreateSession(
        CreateStudySessionDto dto)
    {
        var userId = _currentUserService.UserId;

        var createdSession =
            await _studySessionService.CreateSessionAsync(dto, userId);

        if (createdSession == null)
        {
            ModelState.AddModelError(nameof(dto.StudyId), "Çalışma bulunamadı veya arşivlenmiş.");
            return ValidationProblem(ModelState);
        }

        return CreatedAtAction(
            nameof(GetSession),
            new { id = createdSession.Id },
            createdSession);
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSession(int id)
    {
        var userId = _currentUserService.UserId;

        var deleted =
            await _studySessionService.DeleteSessionAsync(id, userId);

        if (!deleted)
            return Problem(statusCode: 404, title: "Çalışma oturumu bulunamadı.");

        return NoContent();
    }
}
