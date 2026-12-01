using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.DTOs;
using StudyTracker.API.Services;
namespace StudyTracker.API.Controllers;

[Authorize, ApiController, Route("api/[controller]")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
public class CategoryController(ICategoryService categories, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<CategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories(CancellationToken ct) =>
        Ok(await categories.GetAllAsync(currentUser.UserId, ct));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> GetCategory([Range(1, int.MaxValue)] int id, CancellationToken ct)
    {
        var category = await categories.GetByIdAsync(id, currentUser.UserId, ct);
        return category is null ? Problem(statusCode: 404, title: "Category not found.") : Ok(category);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryDto>> CreateCategory(CreateCategoryDto dto, CancellationToken ct)
    {
        var category = await categories.CreateAsync(dto, currentUser.UserId, ct);
        return CreatedAtAction(nameof(GetCategory), new { id = category.Id }, category);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCategory([Range(1, int.MaxValue)] int id, UpdateCategoryDto dto, CancellationToken ct)
    {
        var updated = await categories.UpdateAsync(id, dto, currentUser.UserId, ct);
        return updated ? NoContent() : Problem(statusCode: 404, title: "Category not found.");
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteCategory([Range(1, int.MaxValue)] int id, CancellationToken ct)
    {
        return await categories.DeleteAsync(id, currentUser.UserId, ct) switch
        {
            CategoryDeleteResult.Deleted => NoContent(),
            CategoryDeleteResult.NotFound => Problem(statusCode: 404, title: "Category not found."),
            _ => Problem(statusCode: 409, title: "Category cannot be deleted.",
                detail: "A category that still has studies, including archived ones, cannot be deleted.")
        };
    }
}
