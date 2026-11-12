
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

namespace StudyTracker.API.Controller;

[Authorize]
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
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



[Authorize]
[HttpGet]
public async Task<ActionResult<PagedResult<StudyDto>>> GetStudies(
    [FromQuery]StudyQueryParams queryParams)
{
    var userId = _currentUserService.UserId;

    var studies = await _studyService.GetAllStudiesAsync(userId, queryParams);

    return Ok(studies);
}

    [Authorize]
    [HttpGet("{id}")]
    public async Task<ActionResult<StudyDto>> GetStudy(int id)
    {
        var userId = _currentUserService.UserId;

        var study = await _studyService.GetStudyByIdAsync(id, userId);

        if (study == null)
            return NotFound();

        return Ok(study);
    }


    [Authorize]
    [HttpPost]
    public async Task<ActionResult<Study>> CreateStudy(CreateStudyDto dto)
    {
        var userId = _currentUserService.UserId;

        var study = await _studyService.CreateStudyAsync(dto, userId);

        if (study == null)
            return BadRequest("Kategori bulunamadı.");

        return CreatedAtAction(
            nameof(GetStudy),
            new { id = study.Id },
            study
        );
    }



    [Authorize]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateStudy(int id, UpdateStudyDto dto)
    {
        var userId = _currentUserService.UserId;

        var result = await _studyService.UpdateStudyAsync(id, dto, userId);

        if (!result)
            return NotFound();

        return NoContent();
    }




    [Authorize]
    [HttpDelete("{id}")]
    // Archiving preserves the study's session history.
    public async Task<IActionResult> DeleteStudy(int id)
    {
        var userId = _currentUserService.UserId;

        var result = await _studyService.DeleteStudyAsync(id, userId);

        if (!result)
            return NotFound();

        return NoContent();
    }

    [HttpPost("{id:int}/restore")]
    public async Task<IActionResult> RestoreStudy(int id)
    {
        var restored = await _studyService.RestoreStudyAsync(
            id, _currentUserService.UserId);

        if (!restored)
            return NotFound();

        return NoContent();
    }

    [Authorize]
    [HttpGet("category/{categoryId}")]
    public async Task<ActionResult<IEnumerable<StudyDto>>> GetStudiesByCategory(
    int categoryId)
    {
        var userId = _currentUserService.UserId;

        var studies =
            await _studyService.GetStudiesByCategoryAsync(categoryId, userId);

        return Ok(studies);
    }

    [Authorize]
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

    [Authorize]
    [HttpGet("stats/today")]
    public async Task<ActionResult<StudyStatsDto>> GetTodayStats()
    {
        var userId = _currentUserService.UserId;

        var today = DateTime.UtcNow.Date;

        var stats = await _studyService
            .GetDateRangeStatsAsync(today, today, userId);

        return Ok(stats);
    }

    [Authorize]
    [HttpGet("stats/week")]
    public async Task<ActionResult<StudyStatsDto>> GetWeekStats()
    {
        var userId = _currentUserService.UserId;

        var today = DateTime.UtcNow.Date;
        var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
        var startOfWeek = today.AddDays(-daysSinceMonday);

        var stats = await _studyService
            .GetDateRangeStatsAsync(startOfWeek, today, userId);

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
