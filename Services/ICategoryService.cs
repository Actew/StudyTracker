using StudyTracker.API.DTOs;
namespace StudyTracker.API.Services;

public enum CategoryDeleteResult { Deleted, NotFound, InUse }

public interface ICategoryService
{
    Task<List<CategoryDto>> GetAllAsync(int userId, CancellationToken ct = default);
    Task<CategoryDto?> GetByIdAsync(int id, int userId, CancellationToken ct = default);
    Task<CategoryDto> CreateAsync(CreateCategoryDto dto, int userId, CancellationToken ct = default);
    Task<bool> UpdateAsync(int id, UpdateCategoryDto dto, int userId, CancellationToken ct = default);
    Task<CategoryDeleteResult> DeleteAsync(int id, int userId, CancellationToken ct = default);
}
