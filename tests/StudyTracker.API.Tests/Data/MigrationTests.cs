using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Data;

public sealed class MigrationTests : IAsyncLifetime
{
    private const string InitialPostgreSql = "20261015160331_InitialPostgreSql";
    private const string AddLoginProtection = "20261109124417_AddLoginProtection";
    private const string AddUniqueNormalizedEmail = "20261109183829_AddUniqueNormalizedEmail";

    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync();

    public async ValueTask DisposeAsync()
    {
        if (_database is not null)
            await _database.DisposeAsync();
    }

    [Fact]
    public async Task Migrations_MatchModel()
    {
        await _database.MigrateAsync();
        await using var db = _database.CreateContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task ArchiveMigration_KeepsExistingStudiesActive()
    {
        await _database.MigrateAsync(InitialPostgreSql);
        await using var db = _database.CreateContext();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Users" ("Id", "FirstName", "LastName", "Email", "PasswordHash", "CreatedAt")
            VALUES (1, 'Archive', 'Test', 'archive@example.test', 'test-only', now());
            INSERT INTO "Categories" ("Id", "CategoryName", "CategoryDescription", "CreatedDate", "UpdateTime", "UserId")
            VALUES (1, 'Math', '', now(), now(), 1);
            INSERT INTO "Studies" ("Id", "Title", "TargetMinutes", "IsCompleted", "CreatedAt", "CategoryId", "FocusedMinutes", "UserId")
            VALUES (1, 'Algebra', 60, false, now(), 1, 0, 1);
            """);

        await db.Database.MigrateAsync();

        Assert.False(await db.Studies.AnyAsync(s => s.IsArchived));
    }

    [Fact]
    public async Task EmailMigration_BackfillsNormalizedEmail()
    {
        await _database.MigrateAsync(AddLoginProtection);
        await using var db = _database.CreateContext();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Users" ("FirstName", "LastName", "Email", "PasswordHash", "CreatedAt")
            VALUES ('Legacy', 'Test', ' Legacy@Example.Test ', 'test-only', now());
            """);

        await db.Database.MigrateAsync();

        var user = await db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(" Legacy@Example.Test ", user.Email);
        Assert.Equal("LEGACY@EXAMPLE.TEST", user.NormalizedEmail);
    }

    [Fact]
    public async Task DurationMigration_FailsWhileLegacyMinutesRemain()
    {
        await using var db = await SeedLegacyDurationsAsync();

        await AssertDurationMigrationFailsAsync(db);
        Assert.Equal(30, await LegacyMinutesAsync(db, 1));

        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "StudySessions" ("StudyId", "FocusedMinutes", "SessionDate", "UserId") VALUES (1, 5, now(), 1);
            UPDATE "Studies" SET "FocusedMinutes" = 0 WHERE "Id" = 1;
            """);

        await AssertDurationMigrationFailsAsync(db);
        Assert.Equal(-5, await LegacyMinutesAsync(db, 2));
    }

    [Fact]
    public async Task DurationMigration_UsesSessionsAfterReconciliation()
    {
        await using var db = await SeedLegacyDurationsAsync();
        await ReconcileAsync(db);

        await db.Database.MigrateAsync();

        var service = new StudyService(db);
        var study = await service.GetStudyByIdAsync(1, 1);
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(await LegacyColumnExistsAsync(db));
        Assert.Equal(1, study!.CategoryId);
        Assert.Equal(30, study.TotalFocusedMinutes);
        Assert.Equal(0, (await service.GetStudyByIdAsync(2, 1))!.TotalFocusedMinutes);
        Assert.Equal(2, await db.StudySessions.CountAsync());
    }

    [Fact]
    public async Task DurationMigration_CanBeRolledBackAndReapplied()
    {
        await using var db = await SeedLegacyDurationsAsync();
        await ReconcileAsync(db);
        await db.Database.MigrateAsync();

        await db.GetService<IMigrator>().MigrateAsync(AddUniqueNormalizedEmail);
        // The trash column does not exist yet at this migration, so count rows without the trash filter.
        Assert.Equal(2, await db.StudySessions.IgnoreQueryFilters().CountAsync());

        await db.Database.MigrateAsync();
        Assert.Equal(30, (await new StudyService(db).GetStudyByIdAsync(1, 1))!.TotalFocusedMinutes);
    }

    private async Task<AppDbContext> SeedLegacyDurationsAsync()
    {
        await _database.MigrateAsync(AddUniqueNormalizedEmail);
        var db = _database.CreateContext();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Users" ("Id", "FirstName", "LastName", "Email", "NormalizedEmail", "PasswordHash", "CreatedAt", "FailedLoginAttempts")
            VALUES (1, 'Duration', 'Test', 'duration@example.test', 'DURATION@EXAMPLE.TEST', 'test-only', now(), 0);
            INSERT INTO "Categories" ("Id", "CategoryName", "CategoryDescription", "CreatedDate", "UpdateTime", "UserId")
            VALUES (1, 'Duration', '', now(), now(), 1);
            INSERT INTO "Studies" ("Id", "Title", "TargetMinutes", "IsCompleted", "CreatedAt", "CategoryId", "FocusedMinutes", "UserId", "IsArchived")
            VALUES (1, 'Legacy', 60, false, now(), 1, 30, 1, false), (2, 'Invalid legacy', 60, false, now(), 1, -5, 1, false);
            INSERT INTO "StudySessions" ("StudyId", "FocusedMinutes", "SessionDate", "UserId") VALUES (1, 25, now(), 1);
            """);
        return db;
    }

    // Study 1 has 30 minutes in total and 25 already logged, so the missing 5 minutes become a session.
    private static Task ReconcileAsync(AppDbContext db) =>
        db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "StudySessions" ("StudyId", "FocusedMinutes", "SessionDate", "UserId") VALUES (1, 5, now(), 1);
            UPDATE "Studies" SET "FocusedMinutes" = 0;
            """);

    private static async Task AssertDurationMigrationFailsAsync(AppDbContext db)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());

        Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
        Assert.DoesNotContain(await db.Database.GetAppliedMigrationsAsync(),
            m => m.EndsWith("UseStudySessionsAsDurationSource"));
    }

    private static Task<int> LegacyMinutesAsync(AppDbContext db, int studyId) =>
        db.Database.SqlQuery<int>($"""SELECT "FocusedMinutes" AS "Value" FROM "Studies" WHERE "Id" = {studyId}""")
            .SingleAsync();

    private static Task<bool> LegacyColumnExistsAsync(AppDbContext db) =>
        db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (
                SELECT 1 FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = 'Studies' AND column_name = 'FocusedMinutes') AS "Value"
            """).SingleAsync();
}
