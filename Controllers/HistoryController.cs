using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controllers;

[Authorize, ApiController, Route("api/[controller]")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
public class HistoryController(IHistoryService history, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<HistoryEntryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<HistoryEntryDto>>> GetHistory(
        [FromQuery] HistorySubject? subject = null,
        [FromQuery, Range(1, PaginationLimits.MaxPage)] int page = 1,
        [FromQuery, Range(1, PaginationLimits.MaxPageSize)] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await history.GetPageAsync(currentUser.UserId, subject, page, pageSize, ct));
}
