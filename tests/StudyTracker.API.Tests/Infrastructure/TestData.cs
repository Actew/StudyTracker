using StudyTracker.API.Models;

namespace StudyTracker.API.Tests.Infrastructure;

public static class TestData
{
    public static string Email() => $"{Guid.NewGuid():N}@example.test";

    public static async Task<User> AddUserAsync(AppDbContext db)
    {
        var email = Email();
        var user = new User
        {
            FirstName = "Test",
            LastName = "User",
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = "test-only"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Category> AddCategoryAsync(AppDbContext db, int userId, string name = "Test")
    {
        var category = new Category { CategoryName = name, UserId = userId };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category;
    }
}
