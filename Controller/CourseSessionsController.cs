using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controller;

[Authorize, ApiController, Route("study-sessions")]
public sealed class CourseSessionsController(AppDbContext db,
    IStudySessionService sessions, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CourseSessionDto>>> List(
        [FromQuery, Range(1, 1000000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await db.StudySessions.AsNoTracking().Where(s => s.UserId == currentUser.UserId)
            .OrderByDescending(s => s.SessionDate).ThenByDescending(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new CourseSessionDto(s.Id, s.StudyId, s.Study.Title,
                s.FocusedMinutes, s.SessionDate)).ToListAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CourseSessionDto>> Get(int id)
    {
        var session = await sessions.GetSessionByIdAsync(id, currentUser.UserId);
        return session is null ? NotFound() : Ok(Map(session));
    }

    [HttpPost]
    public async Task<ActionResult<CourseSessionDto>> Create(CreateCourseSessionDto dto)
    {
        var session = await sessions.CreateSessionAsync(new CreateStudySessionDto
            { StudyId = dto.CourseId, FocusedMinutes = dto.FocusedMinutes }, currentUser.UserId);
        if (session is null) return Problem(statusCode: 400,
            title: "Ders bulunamadı veya arşivlenmiş.");
        return CreatedAtAction(nameof(Get), new { id = session.Id }, Map(session));
    }

    private static CourseSessionDto Map(StudySessionDto s) =>
        new(s.Id, s.StudyId, s.StudyTitle, s.FocusedMinutes, s.SessionDate);
}
