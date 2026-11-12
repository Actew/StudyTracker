using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using Npgsql;

namespace StudyTracker.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class CategoryController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly AppDbContext _context;

    public CategoryController(
        ICurrentUserService currentUserService,
        AppDbContext context)
    {
        _currentUserService = currentUserService;
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CategoryDto>>> GetCategories()
    {
        var userId = _currentUserService.UserId;

        var categories = await _context.Categories
            .Where(c => c.UserId == userId)
            .Select(c => new CategoryDto(c.Id, c.CategoryName, c.CategoryDescription))
            .ToListAsync();

        return Ok(categories);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<CategoryDto>> GetCategory(int id)
    {
        var userId = _currentUserService.UserId;

        var category = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.UserId == userId);

        if (category == null)
            return NotFound();

        return Ok(new CategoryDto(category.Id, category.CategoryName, category.CategoryDescription));
    }

    [HttpPost]
    public async Task<ActionResult<CategoryDto>> CreateCategory(
        CreateCategoryDto dto)
    {
        var userId = _currentUserService.UserId;

        var category = new Category
        {
            CategoryName = dto.CategoryName,
            CategoryDescription = dto.CategoryDescription ?? string.Empty,
            UserId = userId,
            CreatedDate = DateTime.UtcNow,
            UpdateTime = DateTime.UtcNow
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetCategory),
            new { id = category.Id },
            new CategoryDto(category.Id, category.CategoryName, category.CategoryDescription));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCategory(
        int id,
        UpdateCategoryDto dto)
    {
        var userId = _currentUserService.UserId;

        var category = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.UserId == userId);

        if (category == null)
            return NotFound();

        category.CategoryName = dto.CategoryName;
        category.CategoryDescription = dto.CategoryDescription ?? string.Empty;
        category.UpdateTime = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var userId = _currentUserService.UserId;

        var category = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.UserId == userId);

        if (category == null)
            return NotFound();

        if (await _context.Studies.AnyAsync(s => s.CategoryId == id))
        {
            return Conflict(new
            {
                message = "Çalışması bulunan kategori silinemez. Arşivlenmiş çalışmalar da buna dahildir."
            });
        }

        _context.Categories.Remove(category);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation,
                ConstraintName: "FK_Studies_Categories_CategoryId"
            })
        {
            // A study may have been added after the pre-check.
            return Conflict(new
            {
                message = "Çalışması bulunan kategori silinemez."
            });
        }

        return NoContent();
    }
}
