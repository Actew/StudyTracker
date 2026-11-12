using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
namespace StudyTracker.API.Services;

public sealed class CategoryService(AppDbContext db) : ICategoryService
{
    public Task<List<CategoryDto>> GetAllAsync(int userId, CancellationToken ct = default) =>
        db.Categories.AsNoTracking().Where(c => c.UserId == userId)
            .OrderBy(c => c.CategoryName).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.CategoryName, c.CategoryDescription)).ToListAsync(ct);

    public Task<CategoryDto?> GetByIdAsync(int id, int userId, CancellationToken ct = default) =>
        db.Categories.AsNoTracking().Where(c => c.Id == id && c.UserId == userId)
            .Select(c => new CategoryDto(c.Id, c.CategoryName, c.CategoryDescription)).SingleOrDefaultAsync(ct);

    public async Task<CategoryDto> CreateAsync(CreateCategoryDto dto, int userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var category = new Category
        {
            CategoryName = dto.CategoryName.Trim(),
            CategoryDescription = dto.CategoryDescription?.Trim() ?? string.Empty,
            CreatedDate = now,
            UpdateTime = now,
            UserId = userId
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return Map(category);
    }

    public async Task<bool> UpdateAsync(int id, UpdateCategoryDto dto, int userId, CancellationToken ct = default)
    {
        var category = await db.Categories.SingleOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (category is null) return false;
        category.CategoryName = dto.CategoryName.Trim();
        category.CategoryDescription = dto.CategoryDescription?.Trim() ?? string.Empty;
        category.UpdateTime = DateTime.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(category).State = EntityState.Detached;
            return false;
        }
        return true;
    }

    public async Task<CategoryDeleteResult> DeleteAsync(int id, int userId, CancellationToken ct = default)
    {
        var category = await db.Categories.SingleOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (category is null) return CategoryDeleteResult.NotFound;
        // Includes archived studies: deleting a category must never erase history.
        if (await db.Studies.AnyAsync(s => s.CategoryId == id, ct)) return CategoryDeleteResult.InUse;
        db.Categories.Remove(category);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (CategoryConstraint.IsReferenceViolation(ex))
        {
            // A study may have been created after the pre-check.
            db.Entry(category).State = EntityState.Unchanged;
            return CategoryDeleteResult.InUse;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(category).State = EntityState.Detached;
            return CategoryDeleteResult.NotFound;
        }
        return CategoryDeleteResult.Deleted;
    }

    private static CategoryDto Map(Category c) => new(c.Id, c.CategoryName, c.CategoryDescription);
}
