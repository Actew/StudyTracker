using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Services;

// Each test changes the database from a second context right before SaveChanges runs.
public sealed class CategoryConcurrencyTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private readonly TestDatabase _database = fixture.Database;
    private int _userId;

    public async ValueTask InitializeAsync()
    {
        await using var db = _database.CreateContext();
        _userId = (await TestData.AddUserAsync(db)).Id;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Delete_WhenStudyIsAdded_ReturnsInUse()
    {
        var categoryId = await CreateCategoryAsync();
        var addStudy = new BeforeSave(async ct =>
        {
            await using var other = _database.CreateContext();
            other.Studies.Add(new Study { Title = "Concurrent", CategoryId = categoryId, TargetMinutes = 60, UserId = _userId });
            await other.SaveChangesAsync(ct);
        });
        await using var db = _database.CreateContext(addStudy);

        var result = await new CategoryService(db).DeleteAsync(categoryId, _userId);

        Assert.Equal(CategoryDeleteResult.InUse, result);
        Assert.True(addStudy.Fired);
        Assert.Equal(EntityState.Unchanged, db.ChangeTracker.Entries<Category>().Single().State);
        await using var check = _database.CreateContext();
        Assert.True(await check.Categories.AnyAsync(c => c.Id == categoryId));
    }

    [Fact]
    public async Task CreateCourse_WhenCategoryIsDeleted_ReturnsNull()
    {
        var categoryId = await CreateCategoryAsync();
        var delete = DeleteBeforeSave(categoryId);
        await using var db = _database.CreateContext(delete);

        var course = await new CourseService(db, new StudyService(db)).CreateAsync(
            new CreateCourseDto { Title = "Course", CategoryId = categoryId }, _userId, default);

        Assert.Null(course);
        Assert.True(delete.Fired);
        Assert.Empty(db.ChangeTracker.Entries<Study>());
    }

    [Fact]
    public async Task CreateStudy_WhenCategoryIsDeleted_ReturnsNull()
    {
        var categoryId = await CreateCategoryAsync();
        var delete = DeleteBeforeSave(categoryId);
        await using var db = _database.CreateContext(delete);

        var study = await new StudyService(db).CreateStudyAsync(
            new CreateStudyDto { Title = "Study", TargetMinutes = 60, CategoryId = categoryId }, _userId);

        Assert.Null(study);
        Assert.True(delete.Fired);
        Assert.Empty(db.ChangeTracker.Entries<Study>());
    }

    [Fact]
    public async Task UpdateStudy_WhenNewCategoryIsDeleted_ReturnsInvalidCategory()
    {
        var currentCategoryId = await CreateCategoryAsync();
        var newCategoryId = await CreateCategoryAsync();
        int studyId;
        await using (var setup = _database.CreateContext())
        {
            var study = new Study { Title = "Original", CategoryId = currentCategoryId, TargetMinutes = 60, UserId = _userId };
            setup.Studies.Add(study);
            await setup.SaveChangesAsync();
            studyId = study.Id;
        }
        var delete = DeleteBeforeSave(newCategoryId);
        await using var db = _database.CreateContext(delete);

        var result = await new StudyService(db).UpdateStudyAsync(studyId,
            new UpdateStudyDto { Title = "Changed", TargetMinutes = 90, CategoryId = newCategoryId }, _userId);

        Assert.Equal(StudyUpdateResult.InvalidCategory, result);
        Assert.True(delete.Fired);
        await using var check = _database.CreateContext();
        var stored = await check.Studies.SingleAsync(s => s.Id == studyId);
        Assert.Equal("Original", stored.Title);
        Assert.Equal(currentCategoryId, stored.CategoryId);
    }

    [Fact]
    public async Task Update_WhenCategoryIsDeleted_ReturnsFalse()
    {
        var categoryId = await CreateCategoryAsync();
        var delete = DeleteBeforeSave(categoryId);
        await using var db = _database.CreateContext(delete);

        var updated = await new CategoryService(db).UpdateAsync(categoryId, new UpdateCategoryDto { CategoryName = "Updated" }, _userId);

        Assert.False(updated);
        Assert.True(delete.Fired);
        Assert.Empty(db.ChangeTracker.Entries<Category>());
    }

    [Fact]
    public async Task Delete_WhenCategoryIsAlreadyDeleted_ReturnsNotFound()
    {
        var categoryId = await CreateCategoryAsync();
        var delete = DeleteBeforeSave(categoryId);
        await using var db = _database.CreateContext(delete);

        var result = await new CategoryService(db).DeleteAsync(categoryId, _userId);

        Assert.Equal(CategoryDeleteResult.NotFound, result);
        Assert.True(delete.Fired);
    }

    private async Task<int> CreateCategoryAsync()
    {
        await using var db = _database.CreateContext();
        var category = await new CategoryService(db).CreateAsync(new CreateCategoryDto { CategoryName = "Test" }, _userId);
        return category.Id;
    }

    private BeforeSave DeleteBeforeSave(int categoryId) => new(async ct =>
    {
        await using var other = _database.CreateContext();
        await other.Categories.Where(c => c.Id == categoryId).ExecuteDeleteAsync(ct);
    });

    private sealed class BeforeSave(Func<CancellationToken, Task> action) : SaveChangesInterceptor
    {
        public bool Fired { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Fired)
            {
                Fired = true;
                await action(cancellationToken);
            }
            return result;
        }
    }
}
