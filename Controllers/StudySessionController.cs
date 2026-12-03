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
        [FromQuery, Range(1, PaginationLimits.MaxPage)] int page = 1,
        [FromQuery, Range(1, PaginationLimits.MaxPageSize)] int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = _currentUserService.UserId;

        var sessions = await _studySessionService.GetPageAsync(userId, page, pageSize, ct);

        return Ok(sessions);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(StudySessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudySessionDto>> GetSession(int id)
    {
        var userId = _currentUserService.UserId;

        var session =
            await _studySessionService.GetSessionByIdAsync(id, userId);

        if (session == null)
            return Problem(statusCode: 404, title: "Study session not found.");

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
            ModelState.AddModelError(nameof(dto.StudyId), "The study was not found or is archived.");
            return ValidationProblem(ModelState);
        }

        return CreatedAtAction(
            nameof(GetSession),
            new { id = createdSession.Id },
            createdSession);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSession(int id)
    {
        var userId = _currentUserService.UserId;

        var deleted =
            await _studySessionService.DeleteSessionAsync(id, userId);

        if (!deleted)
            return Problem(statusCode: 404, title: "Study session not found.");

        return NoContent();
    }

    [HttpGet("deleted")]
    [ProducesResponseType(typeof(IEnumerable<DeletedStudySessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<DeletedStudySessionDto>>> GetDeletedSessions(
        [FromQuery, Range(1, PaginationLimits.MaxPage)] int page = 1,
        [FromQuery, Range(1, PaginationLimits.MaxPageSize)] int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = _currentUserService.UserId;

        var sessions = await _studySessionService.GetDeletedPageAsync(userId, page, pageSize, ct);

        return Ok(sessions);
    }

    [HttpPost("{id:int}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreSession(int id)
    {
        var restored = await _studySessionService.RestoreSessionAsync(
            id, _currentUserService.UserId);

        if (!restored)
            return Problem(statusCode: 404, title: "Study session not found.");

        return NoContent();
    }
}
