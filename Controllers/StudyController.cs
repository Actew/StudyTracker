using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;

namespace StudyTracker.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class StudyController : ControllerBase
{
    private readonly IStudyService _studyService;
    private readonly ICurrentUserService _currentUserService;

    public StudyController(
        IStudyService studyService,
        ICurrentUserService currentUserService)
    {
        _studyService = studyService;
        _currentUserService = currentUserService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<StudyDto>>> GetStudies(
        [FromQuery] StudyQueryParams queryParams)
    {
        var userId = _currentUserService.UserId;

        var studies = await _studyService.GetAllStudiesAsync(userId, queryParams);

        return Ok(studies);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(StudyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudyDto>> GetStudy(int id)
    {
        var userId = _currentUserService.UserId;

        var study = await _studyService.GetStudyByIdAsync(id, userId);

        if (study == null)
            return Problem(statusCode: 404, title: "Çalışma bulunamadı.");

        return Ok(study);
    }

    [HttpPost]
    [ProducesResponseType(typeof(StudyDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<StudyDto>> CreateStudy(CreateStudyDto dto)
    {
        var userId = _currentUserService.UserId;

        var study = await _studyService.CreateStudyAsync(dto, userId);

        if (study == null)
        {
            ModelState.AddModelError(nameof(dto.CategoryId), "Geçerli bir kategori seçin.");
            return ValidationProblem(ModelState);
        }

        return CreatedAtAction(
            nameof(GetStudy),
            new { id = study.Id },
            study
        );
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStudy(int id, UpdateStudyDto dto)
    {
        var userId = _currentUserService.UserId;

        var result = await _studyService.UpdateStudyAsync(id, dto, userId);

        if (result == StudyUpdateResult.NotFound)
            return Problem(statusCode: 404, title: "Çalışma bulunamadı.");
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
    // Archiving preserves the study's session history.
    public async Task<IActionResult> DeleteStudy(int id)
    {
        var userId = _currentUserService.UserId;

        var result = await _studyService.DeleteStudyAsync(id, userId);

        if (!result)
            return Problem(statusCode: 404, title: "Çalışma bulunamadı.");

        return NoContent();
    }

    [HttpPost("{id:int}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreStudy(int id)
    {
        var restored = await _studyService.RestoreStudyAsync(
            id, _currentUserService.UserId);

        if (!restored)
            return Problem(statusCode: 404, title: "Çalışma bulunamadı.");

        return NoContent();
    }

    [HttpGet("category/{categoryId}")]
    public async Task<ActionResult<IEnumerable<StudyDto>>> GetStudiesByCategory(
    int categoryId)
    {
        var userId = _currentUserService.UserId;

        var studies =
            await _studyService.GetStudiesByCategoryAsync(categoryId, userId);

        return Ok(studies);
    }

    [HttpGet("completed")]
    public async Task<ActionResult<IEnumerable<StudyDto>>> GetStudiesByCompleted(
     bool isCompleted)
    {
        var userId = _currentUserService.UserId;

        var studies =
            await _studyService.GetStudiesByCompletedAsync(isCompleted, userId);

        return Ok(studies);
    }

    [HttpGet("stats")]
    public async Task<ActionResult<StudyStatsDto>> GetStats()
    {
        var userId = _currentUserService.UserId;

        var stats = await _studyService.GetStatsAsync(userId);

        return Ok(stats);
    }

    [HttpGet("stats/today")]
    [ProducesResponseType(typeof(DateRangeStatsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DateRangeStatsDto>> GetTodayStats([FromQuery] StatisticsQueryParams query, CancellationToken ct)
    {
        var userId = _currentUserService.UserId;

        var stats = await _studyService.GetPeriodStatsAsync(userId, ReportingPeriod.Day, query.TimeZoneId, ct);

        return Ok(stats);
    }

    [HttpGet("stats/week")]
    [ProducesResponseType(typeof(DateRangeStatsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DateRangeStatsDto>> GetWeekStats([FromQuery] StatisticsQueryParams query, CancellationToken ct)
    {
        var userId = _currentUserService.UserId;

        var stats = await _studyService.GetPeriodStatsAsync(userId, ReportingPeriod.Week, query.TimeZoneId, ct);

        return Ok(stats);
    }

    [HttpGet("stats/categories")]
    public async Task<ActionResult<IEnumerable<CategoryStatsDto>>>
        GetCategoryStats()
    {
        var userId = _currentUserService.UserId;

        var stats = await _studyService.GetCategoryStatsAsync(userId);

        return Ok(stats);
    }

}
