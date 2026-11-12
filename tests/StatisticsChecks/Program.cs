using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;

var checks = 0;
DateTimeOffset Instant(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
DateTime Utc(string value) => Instant(value).UtcDateTime;
void Check(bool passed, string message)
{
    if (!passed) throw new Exception("FAIL: " + message);
    checks++; Console.WriteLine("PASS: " + message);
}
void Window(string now, string zone, ReportingPeriod period, string start, string end)
{
    var window = ReportingCalendar.Current(Instant(now), zone, period);
    Check(window.StartUtc == Utc(start) && window.EndUtcExclusive == Utc(end), "Correct local calendar window: " + zone + " / " + period + " actual " + window.StartUtc.ToString("O") + ".." + window.EndUtcExclusive.ToString("O"));
    Check(window.StartUtc.Kind == DateTimeKind.Utc && window.EndUtcExclusive.Kind == DateTimeKind.Utc, "Window timestamps are UTC");
}
Window("2026-11-12T22:30:00Z", "Europe/Istanbul", ReportingPeriod.Day, "2026-11-12T21:00:00Z", "2026-11-13T21:00:00Z");
Window("2026-11-15T20:59:59Z", "Europe/Istanbul", ReportingPeriod.Week, "2026-11-08T21:00:00Z", "2026-11-15T21:00:00Z");
Window("2026-11-15T21:00:00Z", "Europe/Istanbul", ReportingPeriod.Week, "2026-11-15T21:00:00Z", "2026-11-22T21:00:00Z");
Window("2027-01-01T12:00:00Z", "Europe/Istanbul", ReportingPeriod.Week, "2026-12-27T21:00:00Z", "2027-01-03T21:00:00Z");
Window("2026-03-08T12:00:00Z", "America/New_York", ReportingPeriod.Day, "2026-03-08T05:00:00Z", "2026-03-09T04:00:00Z");
Window("2026-11-01T12:00:00Z", "America/New_York", ReportingPeriod.Day, "2026-11-01T04:00:00Z", "2026-11-02T05:00:00Z");
var springWeek = ReportingCalendar.Current(Instant("2026-03-08T12:00:00Z"), "America/New_York", ReportingPeriod.Week);
var fallWeek = ReportingCalendar.Current(Instant("2026-11-01T12:00:00Z"), "America/New_York", ReportingPeriod.Week);
Check((springWeek.EndUtcExclusive - springWeek.StartUtc).TotalHours == 167, "DST spring week is 167 hours");
Check((fallWeek.EndUtcExclusive - fallWeek.StartUtc).TotalHours == 169, "DST fall week is 169 hours");
Window("2018-11-04T12:00:00Z", "America/Sao_Paulo", ReportingPeriod.Day, "2018-11-04T03:00:00Z", "2018-11-05T02:00:00Z");
// Use a historical transition: Cuba changed its future DST rules in October 2026.
Window("2025-11-02T12:00:00Z", "America/Havana", ReportingPeriod.Day, "2025-11-02T04:00:00Z", "2025-11-03T05:00:00Z");
Check(!ReportingCalendar.TryGetTimeZone("Invalid/Zone", out _), "Unknown zone rejected");
Check(!ReportingCalendar.TryGetTimeZone("Turkey Standard Time", out _), "Platform-specific Windows zone ID rejected");

var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set STUDYTRACKER_TEST_CONNECTION to a local test server with CREATE DATABASE permission."));
var name = "studytracker_statistics_test_" + Guid.NewGuid().ToString("N");
settings.Database = "postgres";
await using var admin = new NpgsqlConnection(settings.ConnectionString);
await admin.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin)) await create.ExecuteNonQueryAsync();
settings.Database = name;
var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(settings.ConnectionString).Options;
try
{
    await using var db = new AppDbContext(options);
    await db.Database.MigrateAsync();
    User Person(string email) => new() { FirstName = "Statistics", LastName = "Check", Email = email, NormalizedEmail = email.ToUpperInvariant(), PasswordHash = "test-only" };
    var user = Person("stats@example.test"); var other = Person("other@example.test"); var empty = Person("empty@example.test");
    var zero = Person("zero@example.test"); var over = Person("over@example.test");
    db.Users.AddRange(user, other, empty, zero, over); await db.SaveChangesAsync();
    var category = new Category { CategoryName = "Reports", UserId = user.Id };
    var otherCategory = new Category { CategoryName = "Other", UserId = other.Id };
    var zeroCategory = new Category { CategoryName = "Zero", UserId = zero.Id };
    var overCategory = new Category { CategoryName = "Over", UserId = over.Id };
    db.Categories.AddRange(category, otherCategory, zeroCategory, overCategory); await db.SaveChangesAsync();
    Study Study(string title, int target, int owner, int categoryId, bool archived = false) => new() { Title = title, TargetMinutes = target, UserId = owner, CategoryId = categoryId, IsArchived = archived };
    var main = Study("Main", 60, user.Id, category.Id); var archived = Study("Archive", 40, user.Id, category.Id, true);
    var untouched = Study("No sessions", 999, user.Id, category.Id); var foreign = Study("Foreign", 200, other.Id, otherCategory.Id);
    var noTarget = Study("Legacy zero", 0, zero.Id, zeroCategory.Id); var exceeded = Study("Exceeded", 10, over.Id, overCategory.Id);
    db.Studies.AddRange(main, archived, untouched, foreign, noTarget, exceeded); await db.SaveChangesAsync();
    StudySession Session(Study study, int minutes, string date) => new() { StudyId = study.Id, UserId = study.UserId, FocusedMinutes = minutes, SessionDate = Utc(date) };
    db.StudySessions.AddRange(Session(main, 7, "2026-11-12T20:59:59Z"), Session(main, 25, "2026-11-12T21:00:00Z"),
        Session(main, 15, "2026-11-13T20:59:59Z"), Session(main, 30, "2026-11-13T21:00:00Z"),
        Session(archived, 10, "2026-11-12T22:00:00Z"), Session(foreign, 500, "2026-11-12T22:00:00Z"),
        Session(noTarget, 60, "2026-11-12T22:00:00Z"), Session(exceeded, 25, "2026-11-12T22:00:00Z"));
    await db.SaveChangesAsync();
    var clock = new FixedClock(Instant("2026-11-12T22:30:00Z"));
    var service = new StudyService(db, clock);
    var today = await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Day, "Europe/Istanbul");
    Check(today.TotalFocusedMinutes == 50 && today.TotalSessions == 3, "Local midnight is inclusive; next midnight exclusive");
    Check(today.TotalStudies == 2 && today.TotalTargetMinutes == 100 && today.FocusRate == 50, "Period denominator counts studied targets once, including archived study");
    Check(today.TimeZoneId == "Europe/Istanbul" && today.PeriodStartUtc == Utc("2026-11-12T21:00:00Z"), "Response identifies actual zone and boundaries");
    var utcDay = await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Day, "UTC");
    Check(utcDay.TotalFocusedMinutes == 42 && utcDay.TotalTargetMinutes == 100, "Same instant has a different UTC calendar day");
    var week = await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Week, "Europe/Istanbul");
    Check(week.TotalFocusedMinutes == 87 && week.TotalTargetMinutes == 100 && week.FocusRate == 87, "Calendar week aggregates sessions without multiplying targets");
    var overall = await service.GetStatsAsync(user.Id);
    Check(overall.TotalFocusedMinutes == 87 && overall.TotalTargetMinutes == 1099, "All-time denominator includes unstudied and archived study targets");
    Check(overall.FocusRate == Math.Round(87d / 1099 * 100, 2), "Overall ratio uses documented all-time target denominator");
    var categories = await service.GetCategoryStatsAsync(user.Id);
    Check(categories.Single().TotalFocusedMinutes == 87 && categories.Single().TotalTargetMinutes == 1099, "Category totals include archived history and all targets");
    main.TargetMinutes = 120; await db.SaveChangesAsync();
    var changed = await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Day, "Europe/Istanbul");
    Check(changed.TotalFocusedMinutes == 50 && changed.TotalTargetMinutes == 160 && changed.FocusRate == 31.25, "Ratio uses current targets; target edits do not alter recorded minutes");
    main.TargetMinutes = 60; await db.SaveChangesAsync();
    await service.DeleteStudyAsync(main.Id, user.Id);
    var after = await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Day, "Europe/Istanbul");
    Check(after.TotalFocusedMinutes == today.TotalFocusedMinutes && after.TotalTargetMinutes == today.TotalTargetMinutes && after.FocusRate == today.FocusRate, "Archiving does not change historical period report");
    await service.RestoreStudyAsync(main.Id, user.Id);
    var emptyDay = await service.GetPeriodStatsAsync(empty.Id, ReportingPeriod.Day, "Europe/Istanbul");
    var emptyAll = await service.GetStatsAsync(empty.Id);
    Check(emptyDay.TotalSessions == 0 && emptyDay.TotalStudies == 0 && emptyDay.TotalFocusedMinutes == 0 && emptyDay.TotalTargetMinutes == 0 && emptyDay.FocusRate == 0, "Empty period returns zeros, not null or division errors");
    Check(emptyAll.TotalStudies == 0 && emptyAll.FocusRate == 0 && (await service.GetCategoryStatsAsync(empty.Id)).Count == 0, "Empty all-time/category reports are stable");
    Check((await service.GetPeriodStatsAsync(other.Id, ReportingPeriod.Day, "Europe/Istanbul")).TotalFocusedMinutes == 500, "Reporting isolates each user's sessions");
    Check((await service.GetPeriodStatsAsync(zero.Id, ReportingPeriod.Day, "Europe/Istanbul")).FocusRate == 0, "Zero legacy target never divides by zero");
    Check((await service.GetPeriodStatsAsync(over.Id, ReportingPeriod.Day, "Europe/Istanbul")).FocusRate == 250, "Target progress may exceed 100 percent");
    db.StudySessions.AddRange(Session(main, 1, "2026-11-15T20:59:59Z"), Session(main, 2, "2026-11-15T21:00:00Z"), Session(main, 3, "2026-11-22T21:00:00Z"));
    await db.SaveChangesAsync();
    clock.Now = Instant("2026-11-15T20:59:59Z");
    Check((await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Week, "Europe/Istanbul")).TotalFocusedMinutes == 88, "Sunday still belongs to previous week");
    clock.Now = Instant("2026-11-15T21:00:00Z");
    Check((await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Week, "Europe/Istanbul")).TotalFocusedMinutes == 2, "Monday boundary starts new week and excludes next Monday");
    db.StudySessions.AddRange(Session(main, 5, "2026-11-01T05:30:00Z"), Session(main, 6, "2026-11-01T06:30:00Z"));
    await db.SaveChangesAsync(); clock.Now = Instant("2026-11-01T12:00:00Z");
    Check((await service.GetPeriodStatsAsync(user.Id, ReportingPeriod.Day, "America/New_York")).TotalFocusedMinutes == 11, "Repeated DST local hour counts both distinct UTC instants once");
    var rejected = false;
    try { await service.GetDateRangeStatsAsync(DateTime.SpecifyKind(Utc("2026-11-12T00:00:00Z"), DateTimeKind.Unspecified), Utc("2026-11-12T00:00:00Z"), user.Id); }
    catch (ArgumentException) { rejected = true; }
    Check(rejected, "Compatibility range rejects unspecified-kind dates");
    rejected = false;
    try { await service.GetDateRangeStatsAsync(Utc("2026-11-13T00:00:00Z"), Utc("2026-11-12T00:00:00Z"), user.Id); }
    catch (ArgumentException) { rejected = true; }
    Check(rejected, "Reversed date range is rejected");
    clock.Now = Instant("2026-11-12T22:30:00Z");
    var saved = await new StudySessionService(db, clock).CreateSessionAsync(new CreateStudySessionDto { StudyId = untouched.Id, FocusedMinutes = 9 }, user.Id);
    Check(saved!.SessionDate == clock.Now.UtcDateTime && saved.SessionDate.Kind == DateTimeKind.Utc, "New session timestamp comes from UTC clock");
    db.ChangeTracker.Clear();
    Check((await db.StudySessions.AsNoTracking().SingleAsync(s => s.Id == saved.Id)).SessionDate.Kind == DateTimeKind.Utc, "PostgreSQL session timestamp round-trips as UTC");
    Console.WriteLine($"PASS: all {checks} statistics/calendar checks.");
}
finally
{
    NpgsqlConnection.ClearAllPools();
    await using var drop = new NpgsqlCommand($"DROP DATABASE {name} WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}
sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
