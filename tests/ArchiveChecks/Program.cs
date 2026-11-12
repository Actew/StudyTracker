using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

var settings = new NpgsqlConnectionStringBuilder(
    Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set STUDYTRACKER_TEST_CONNECTION to a test server with CREATE DATABASE permission."));
var testDatabase = "studytracker_archive_test_" + Guid.NewGuid().ToString("N");
settings.Database = "postgres";
await using var admin = new NpgsqlConnection(settings.ConnectionString);
await admin.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE {testDatabase}", admin))
    await create.ExecuteNonQueryAsync();

try
{
    settings.Database = testDatabase;
    var connection = settings.ConnectionString;
    await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(connection).Options);
    if ((await db.Database.GetAppliedMigrationsAsync()).Any())
        throw new InvalidOperationException("Tests require a new database with no applied migrations.");

    await db.GetService<IMigrator>().MigrateAsync("20261015160331_InitialPostgreSql");
    await db.Database.ExecuteSqlRawAsync("""
    INSERT INTO "Users" ("Id", "FirstName", "LastName", "Email", "PasswordHash", "CreatedAt")
    VALUES (1, 'Archive', 'Test', 'archive@example.test', 'test-only', now()),
           (2, 'Other', 'User', 'other@example.test', 'test-only', now());
    INSERT INTO "Categories" ("Id", "CategoryName", "CategoryDescription", "CreatedDate", "UpdateTime", "UserId")
    VALUES (1, 'Math', '', now(), now(), 1), (2, 'Other', '', now(), now(), 2);
    INSERT INTO "Studies" ("Id", "Title", "TargetMinutes", "IsCompleted", "CreatedAt", "CategoryId", "FocusedMinutes", "UserId")
    VALUES (1, 'Algebra', 60, false, now(), 1, 0, 1), (2, 'Foreign study', 30, false, now(), 2, 0, 2);
    INSERT INTO "StudySessions" ("StudyId", "FocusedMinutes", "SessionDate", "UserId")
    VALUES (1, 25, now(), 1);
    """);
    await db.Database.MigrateAsync();
    Check(!await db.Studies.AnyAsync(s => s.IsArchived), "Migration preserves existing studies as active");

    var service = new StudyService(db);
    var sessions = new StudySessionService(db);
    var before = await service.GetStatsAsync(1);
    var date = DateTime.UtcNow.Date;
    var beforeDate = await service.GetDateRangeStatsAsync(date, date, 1);
    Check(!await service.DeleteStudyAsync(1, 2), "Foreign user cannot archive");
    Check(await service.DeleteStudyAsync(1, 1), "Owner can archive");
    Check(await service.DeleteStudyAsync(1, 1), "Repeated archive succeeds");
    db.ChangeTracker.Clear();
    Check(await db.Studies.AnyAsync(s => s.Id == 1 && s.IsArchived), "Study row remains archived");
    Check(await db.StudySessions.CountAsync(s => s.StudyId == 1) == 1, "Session history survives");
    Check((await service.GetAllStudiesAsync(1, new())).TotalCount == 0, "Default list hides archive");
    Check(await service.GetStudyByIdAsync(1, 1) == null, "Active detail hides archive");
    Check(!(await service.GetStudiesByCategoryAsync(1, 1)).Any(), "Category list hides archive");
    Check(!(await service.GetStudiesByCompletedAsync(false, 1)).Any(), "Completed filter hides archive");
    var archive = await service.GetAllStudiesAsync(1, new() { IsArchived = true, Search = "ALG" });
    Check(archive.TotalCount == 1 && archive.Items.Single().IsArchived, "Archive supports search and DTO status");
    Check((await service.GetAllStudiesAsync(2, new() { IsArchived = true })).TotalCount == 0, "Archive list isolates users");
    Check(await service.UpdateStudyAsync(1, new UpdateStudyDto { Title = "Changed", TargetMinutes = 60, CategoryId = 1 }, 1) == StudyUpdateResult.NotFound, "Archive is read-only until restored");
    Check(await sessions.CreateSessionAsync(new() { StudyId = 1, FocusedMinutes = 10 }, 1) == null, "Cannot add session to archive");
    Check((await sessions.GetAllSessionsAsync(1)).Count() == 1, "Historical sessions remain visible");
    var after = await service.GetStatsAsync(1);
    Check(before.TotalStudies == after.TotalStudies && before.TotalFocusedMinutes == after.TotalFocusedMinutes && before.FocusRate == after.FocusRate, "Overall history unchanged");
    var afterDate = await service.GetDateRangeStatsAsync(date, date, 1);
    Check(beforeDate.TotalFocusedMinutes == afterDate.TotalFocusedMinutes && beforeDate.TotalStudies == afterDate.TotalStudies, "Date history unchanged");
    Check((await service.GetCategoryStatsAsync(1)).Single().TotalFocusedMinutes == 25, "Category history unchanged");
    var categories = new CategoryService(db);
    Check(await categories.DeleteAsync(1, 1) == CategoryDeleteResult.InUse, "Category service protects archived studies");
    try
    {
        await db.Database.ExecuteSqlRawAsync("DELETE FROM \"Categories\" WHERE \"Id\" = 1");
        throw new Exception("FAIL: Category foreign key must restrict deletion");
    }
    catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation)
    {
        Console.WriteLine("PASS: Database foreign key protects archive from cascade deletion");
    }
    Check(!await service.RestoreStudyAsync(1, 2), "Foreign user cannot restore");
    Check(!await service.RestoreStudyAsync(999, 1), "Missing restore returns false");
    Check(await service.RestoreStudyAsync(1, 1), "Owner can restore");
    Check(await service.RestoreStudyAsync(1, 1), "Repeated restore succeeds");
    Check((await service.GetAllStudiesAsync(1, new())).TotalCount == 1, "Restored study returns to active list");
    Check(await sessions.CreateSessionAsync(new() { StudyId = 1, FocusedMinutes = 10 }, 1) != null, "Restored study accepts sessions");
    Console.WriteLine("All archive checks passed.");

    static void Check(bool passed, string description)
    {
        if (!passed) throw new Exception($"FAIL: {description}");
        Console.WriteLine($"PASS: {description}");
    }

}
finally
{
    NpgsqlConnection.ClearAllPools();
    // The database name is generated above; the application database is never selected.
    await using var drop = new NpgsqlCommand($"DROP DATABASE {testDatabase} WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}
