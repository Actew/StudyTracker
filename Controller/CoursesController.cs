using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controllers;

[Authorize, ApiController, Route("courses")]
public sealed class CoursesController(CourseService courses, IStudyService studies, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<CourseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CourseDto>>> List(
        [FromQuery, Range(1, PaginationLimits.MaxPage)] int page = 1,
        [FromQuery, Range(1, PaginationLimits.MaxPageSize)] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await courses.ListAsync(currentUser.UserId, page, pageSize, ct));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CourseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CourseDto>> Get(int id, CancellationToken ct)
    {
        var course = await courses.FindAsync(id, currentUser.UserId, ct);
        return course is null ? Problem(statusCode: 404, title: "Ders bulunamadı.") : Ok(course);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CourseDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CourseDto>> Create(CreateCourseDto dto, CancellationToken ct)
    {
        var course = await courses.CreateAsync(dto, currentUser.UserId, ct);
        if (course is null)
        {
            ModelState.AddModelError(nameof(dto.CategoryId), "Geçerli bir kategori seçin.");
            return ValidationProblem(ModelState);
        }
        return CreatedAtAction(nameof(Get), new { id = course.Id }, course);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, UpdateStudyDto dto)
    {
        var result = await studies.UpdateStudyAsync(id, dto, currentUser.UserId);
        if (result == StudyUpdateResult.NotFound) return Problem(statusCode: 404, title: "Ders bulunamadı.");
        if (result == StudyUpdateResult.InvalidCategory)
        {
            ModelState.AddModelError(nameof(dto.CategoryId), "Geçerli bir kategori seçin.");
            return ValidationProblem(ModelState);
        }
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(int id) =>
        await studies.DeleteStudyAsync(id, currentUser.UserId)
            ? NoContent() : Problem(statusCode: 404, title: "Ders bulunamadı.");

    [HttpPost("{id:int}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Restore(int id) =>
        await studies.RestoreStudyAsync(id, currentUser.UserId)
            ? NoContent() : Problem(statusCode: 404, title: "Ders bulunamadı.");
}
