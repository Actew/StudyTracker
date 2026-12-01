using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controllers;

[Authorize, ApiController, Route("study-sessions")]
public sealed class CourseSessionsController(
    IStudySessionService sessions, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<CourseSessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CourseSessionDto>>> List(
        [FromQuery, Range(1, PaginationLimits.MaxPage)] int page = 1,
        [FromQuery, Range(1, PaginationLimits.MaxPageSize)] int pageSize = 20, CancellationToken ct = default) =>
        Ok((await sessions.GetPageAsync(currentUser.UserId, page, pageSize, ct)).Select(Map).ToList());

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CourseSessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CourseSessionDto>> Get(int id)
    {
        var session = await sessions.GetSessionByIdAsync(id, currentUser.UserId);
        return session is null ? Problem(statusCode: 404, title: "Çalışma oturumu bulunamadı.") : Ok(Map(session));
    }

    [HttpPost]
    [ProducesResponseType(typeof(CourseSessionDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CourseSessionDto>> Create(CreateCourseSessionDto dto)
    {
        var session = await sessions.CreateSessionAsync(new CreateStudySessionDto
        { StudyId = dto.CourseId, FocusedMinutes = dto.FocusedMinutes }, currentUser.UserId);
        if (session is null)
        {
            ModelState.AddModelError(nameof(dto.CourseId), "Ders bulunamadı veya arşivlenmiş.");
            return ValidationProblem(ModelState);
        }
        return CreatedAtAction(nameof(Get), new { id = session.Id }, Map(session));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id) =>
        await sessions.DeleteSessionAsync(id, currentUser.UserId)
            ? NoContent() : Problem(statusCode: 404, title: "Çalışma oturumu bulunamadı.");

    private static CourseSessionDto Map(StudySessionDto s) =>
        new(s.Id, s.StudyId, s.StudyTitle, s.FocusedMinutes, s.SessionDate);
}
