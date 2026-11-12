using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set STUDYTRACKER_TEST_CONNECTION to a local test server with CREATE DATABASE permission."));
var name = "studytracker_duration_test_" + Guid.NewGuid().ToString("N");
settings.Database = "postgres";
await using var admin = new NpgsqlConnection(settings.ConnectionString);
await admin.OpenAsync();
await using (var command = new NpgsqlCommand($"CREATE DATABASE {name}", admin)) await command.ExecuteNonQueryAsync();
settings.Database = name;
var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(settings.ConnectionString).Options;
var checks = 0;
try
{
    await using var db = new AppDbContext(options);
    await db.GetService<IMigrator>().MigrateAsync("20261109183829_AddUniqueNormalizedEmail");
    await db.Database.ExecuteSqlRawAsync("""
        INSERT INTO "Users" ("Id","FirstName","LastName","Email","NormalizedEmail","PasswordHash","CreatedAt","FailedLoginAttempts")
        VALUES (1,'Duration','Test','duration@example.test','DURATION@EXAMPLE.TEST','test-only',now(),0);
        INSERT INTO "Categories" ("Id","CategoryName","CategoryDescription","CreatedDate","UpdateTime","UserId")
        VALUES (1,'Duration','',now(),now(),1);
        INSERT INTO "Studies" ("Id","Title","TargetMinutes","IsCompleted","CreatedAt","CategoryId","FocusedMinutes","UserId","IsArchived")
        VALUES (1,'Legacy',60,false,now(),1,30,1,false),(2,'Invalid legacy',60,false,now(),1,-5,1,false);
        INSERT INTO "StudySessions" ("StudyId","FocusedMinutes","SessionDate","UserId") VALUES (1,25,now(),1);
        """);
    async Task MustRefuse()
    {
        var refused = false;
        try { await db.Database.MigrateAsync(); }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.RaiseException) { refused = true; }
        Check(refused, "Unreconciled legacy duration blocks migration");
        Check(!(await db.Database.GetAppliedMigrationsAsync()).Any(m => m.EndsWith("UseStudySessionsAsDurationSource")),
            "Rejected migration is not recorded as applied");
    }
    await MustRefuse();
    Check(await db.Database.SqlQuery<int>($"""SELECT "FocusedMinutes" AS "Value" FROM "Studies" WHERE "Id"=1""").SingleAsync() == 30,
        "Positive legacy value survives failed migration");
    // The fixture explicitly defines 30 as the cumulative total, with 25 already logged.
    // Reconcile its known missing 5-minute session; real data requires operator review.
    await db.Database.ExecuteSqlRawAsync("""
        INSERT INTO "StudySessions" ("StudyId","FocusedMinutes","SessionDate","UserId") VALUES (1,5,now(),1);
        UPDATE "Studies" SET "FocusedMinutes"=0 WHERE "Id"=1;
        """);
    await MustRefuse();
    Check(await db.Database.SqlQuery<int>($"""SELECT "FocusedMinutes" AS "Value" FROM "Studies" WHERE "Id"=2""").SingleAsync() == -5,
        "Negative legacy value also blocks deletion");
    await db.Database.ExecuteSqlRawAsync("""UPDATE "Studies" SET "FocusedMinutes"=0 WHERE "Id"=2""");
    await db.Database.MigrateAsync();
    Check(!db.Database.HasPendingModelChanges(), "Snapshot matches new model");
    Check(!await db.Database.SqlQuery<bool>($"""SELECT EXISTS(SELECT 1 FROM information_schema.columns WHERE table_schema='public' AND table_name='Studies' AND column_name='FocusedMinutes') AS "Value" """).SingleAsync(),
        "Redundant Study duration column removed");
    var service = new StudyService(db);
    var dto = await service.GetStudyByIdAsync(1, 1);
    Check(dto is { CategoryId: 1, TotalFocusedMinutes: 30 }, "Reconciled history is calculated from sessions");
    Check((await service.GetStudyByIdAsync(2, 1))!.TotalFocusedMinutes == 0, "Empty session total is zero");
    Check(await db.StudySessions.CountAsync() == 2, "Migration preserves session rows without duplicating totals");
    await db.GetService<IMigrator>().MigrateAsync("20261109183829_AddUniqueNormalizedEmail");
    Check(await db.StudySessions.CountAsync() == 2, "Rollback preserves session history");
    await db.Database.MigrateAsync();
    Check((await service.GetStudyByIdAsync(1, 1))!.TotalFocusedMinutes == 30, "Reapplying migration does not duplicate time");
    Console.WriteLine($"PASS: all {checks} duration migration checks.");
}
finally
{
    NpgsqlConnection.ClearAllPools();
    await using var command = new NpgsqlCommand($"DROP DATABASE {name} WITH (FORCE)", admin);
    await command.ExecuteNonQueryAsync();
}
void Check(bool passed, string message)
{
    if (!passed) throw new Exception("FAIL: " + message);
    checks++; Console.WriteLine("PASS: " + message);
}
