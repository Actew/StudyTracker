using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controllers;

[Authorize, ApiController, Route("study-sessions")]
public sealed class CourseSessionsController(AppDbContext db,
    IStudySessionService sessions, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<CourseSessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CourseSessionDto>>> List(
        [FromQuery, Range(1, 1000000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await db.StudySessions.AsNoTracking().Where(s => s.UserId == currentUser.UserId)
            .OrderByDescending(s => s.SessionDate).ThenByDescending(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new CourseSessionDto(s.Id, s.StudyId, s.Study.Title,
                s.FocusedMinutes, s.SessionDate)).ToListAsync(ct));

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

    private static CourseSessionDto Map(StudySessionDto s) =>
        new(s.Id, s.StudyId, s.StudyTitle, s.FocusedMinutes, s.SessionDate);
}
