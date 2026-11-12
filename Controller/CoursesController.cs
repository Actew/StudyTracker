using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controller;

[Authorize, ApiController, Route("courses")]
public sealed class CoursesController(CourseService courses, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CourseDto>>> List(
        [FromQuery, Range(1, 1000000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await courses.ListAsync(currentUser.UserId, page, pageSize, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CourseDto>> Get(int id, CancellationToken ct)
    {
        var course = await courses.FindAsync(id, currentUser.UserId, ct);
        return course is null ? NotFound() : Ok(course);
    }

    [HttpPost]
    public async Task<ActionResult<CourseDto>> Create(CreateCourseDto dto, CancellationToken ct)
    {
        var course = await courses.CreateAsync(dto, currentUser.UserId, ct);
        if (course is null) return Problem(statusCode: 400, title: "Kategori bulunamadı.");
        return CreatedAtAction(nameof(Get), new { id = course.Id }, course);
    }
}
