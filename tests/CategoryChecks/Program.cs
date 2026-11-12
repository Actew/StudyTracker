using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set STUDYTRACKER_TEST_CONNECTION to a local server with CREATE DATABASE permission."));
var name = "studytracker_category_test_" + Guid.NewGuid().ToString("N");
settings.Database = "postgres";
await using var admin = new NpgsqlConnection(settings.ConnectionString);
await admin.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin)) await create.ExecuteNonQueryAsync();
settings.Database = name;
var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(settings.ConnectionString).Options;
var checks = 0;
try
{
    await using var db = new AppDbContext(options);
    await db.Database.MigrateAsync();
    var user = new User
    {
        FirstName = "Category",
        LastName = "Check",
        Email = "category@example.test",
        NormalizedEmail = "CATEGORY@EXAMPLE.TEST",
        PasswordHash = "test-only"
    };
    db.Users.Add(user); await db.SaveChangesAsync();
    var userId = user.Id;
    async Task<int> Category(string title) => (await new CategoryService(db).CreateAsync(
        new CreateCategoryDto { CategoryName = title }, userId)).Id;
    DbContextOptions<AppDbContext> WithHook(BeforeSave hook) =>
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(settings.ConnectionString).AddInterceptors(hook).Options;
    BeforeSave DeleteBeforeSave(int id) => new(async ct =>
    {
        await using var other = new AppDbContext(options);
        await other.Categories.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
    });

    var linkedCategory = await Category("Concurrent insert");
    var insert = new BeforeSave(async ct =>
    {
        await using var other = new AppDbContext(options);
        other.Studies.Add(new Study { Title = "Concurrent study", CategoryId = linkedCategory, TargetMinutes = 60, UserId = userId });
        await other.SaveChangesAsync(ct);
    });
    await using (var race = new AppDbContext(WithHook(insert)))
    {
        Check(await new CategoryService(race).DeleteAsync(linkedCategory, userId) == CategoryDeleteResult.InUse,
            "Concurrent study creation becomes category conflict");
        Check(insert.Fired, "Concurrent insert happens after deletion pre-check");
        Check(race.ChangeTracker.Entries<Category>().Single().State == EntityState.Unchanged,
            "Failed delete does not leave pending deletion");
    }
    Check(await db.Categories.AnyAsync(c => c.Id == linkedCategory), "Concurrent FK conflict preserves category");
    var studyId = await db.Studies.Where(s => s.CategoryId == linkedCategory).Select(s => s.Id).SingleAsync();

    var courseCategory = await Category("Course insertion race");
    var courseDelete = DeleteBeforeSave(courseCategory);
    await using (var race = new AppDbContext(WithHook(courseDelete)))
    {
        var course = await new CourseService(race).CreateAsync(new CreateCourseDto { Title = "Course", CategoryId = courseCategory }, userId, default);
        Check(course is null && courseDelete.Fired, "Concurrent category deletion becomes invalid Course category");
        Check(!race.ChangeTracker.Entries<Study>().Any(), "Failed Course creation is detached");
    }

    var studyCategory = await Category("Study insertion race");
    var studyDelete = DeleteBeforeSave(studyCategory);
    await using (var race = new AppDbContext(WithHook(studyDelete)))
    {
        var study = await new StudyService(race).CreateStudyAsync(new CreateStudyDto { Title = "Study", TargetMinutes = 60, CategoryId = studyCategory }, userId);
        Check(study is null && studyDelete.Fired, "Concurrent category deletion becomes invalid Study category");
        Check(!race.ChangeTracker.Entries<Study>().Any(), "Failed Study creation is detached");
    }

    var destination = await Category("Study update race");
    var destinationDelete = DeleteBeforeSave(destination);
    await using (var race = new AppDbContext(WithHook(destinationDelete)))
    {
        var result = await new StudyService(race).UpdateStudyAsync(studyId,
            new UpdateStudyDto { Title = "Must not persist", TargetMinutes = 90, CategoryId = destination }, userId);
        Check(result == StudyUpdateResult.InvalidCategory && destinationDelete.Fired,
            "Concurrent category deletion becomes invalid update category");
    }
    Check(await db.Studies.AsNoTracking().AnyAsync(s => s.Id == studyId && s.CategoryId == linkedCategory && s.Title == "Concurrent study"),
        "Failed update preserves stored study values");

    var disappearingUpdate = await Category("Disappearing update");
    var updateDelete = DeleteBeforeSave(disappearingUpdate);
    await using (var race = new AppDbContext(WithHook(updateDelete)))
    {
        Check(!await new CategoryService(race).UpdateAsync(disappearingUpdate,
            new UpdateCategoryDto { CategoryName = "Updated" }, userId) && updateDelete.Fired,
            "Category removed during update becomes not found");
        Check(!race.ChangeTracker.Entries<Category>().Any(), "Disappearing update is detached");
    }
    var disappearingDelete = await Category("Disappearing delete");
    var secondDelete = DeleteBeforeSave(disappearingDelete);
    await using (var race = new AppDbContext(WithHook(secondDelete)))
    {
        Check(await new CategoryService(race).DeleteAsync(disappearingDelete, userId) == CategoryDeleteResult.NotFound && secondDelete.Fired,
            "Category removed during delete becomes not found");
    }
    Console.WriteLine($"PASS: all {checks} category concurrency checks.");
}
finally
{
    NpgsqlConnection.ClearAllPools();
    await using var drop = new NpgsqlCommand($"DROP DATABASE {name} WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}
void Check(bool success, string message)
{
    if (!success) throw new Exception("FAIL: " + message);
    checks++; Console.WriteLine("PASS: " + message);
}

sealed class BeforeSave(Func<CancellationToken, Task> action) : SaveChangesInterceptor
{
    public bool Fired { get; private set; }
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Fired) { Fired = true; await action(cancellationToken); }
        return result;
    }
}
