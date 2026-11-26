using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Services;

public sealed class StatisticsTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private const string Istanbul = "Europe/Istanbul";

    private readonly FixedClock _clock = new(Instant("2026-11-12T22:30:00Z"));
    private AppDbContext _db = null!;
    private StudyService _service = null!;
    private int _userId;
    private int _categoryId;
    private Study _main = null!;

    public async ValueTask InitializeAsync()
    {
        _db = fixture.Database.CreateContext();
        _service = new StudyService(_db, _clock);

        _userId = (await TestData.AddUserAsync(_db)).Id;
        _categoryId = (await TestData.AddCategoryAsync(_db, _userId)).Id;
        _main = await AddStudyAsync(_userId, _categoryId, 60);
        var archived = await AddStudyAsync(_userId, _categoryId, 40, archived: true);
        await AddStudyAsync(_userId, _categoryId, 999);

        await AddSessionsAsync(
            (_main, 7, "2026-11-12T20:59:59Z"),
            (_main, 25, "2026-11-12T21:00:00Z"),
            (_main, 15, "2026-11-13T20:59:59Z"),
            (_main, 30, "2026-11-13T21:00:00Z"),
            (archived, 10, "2026-11-12T22:00:00Z"));
    }

    public ValueTask DisposeAsync() => _db?.DisposeAsync() ?? ValueTask.CompletedTask;

    [Fact]
    public async Task Day_UsesLocalMidnight()
    {
        var stats = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, Istanbul);

        Assert.Equal(50, stats.TotalFocusedMinutes);
        Assert.Equal(3, stats.TotalSessions);
        Assert.Equal(2, stats.TotalStudies);
        Assert.Equal(100, stats.TotalTargetMinutes);
        Assert.Equal(50, stats.FocusRate);
        Assert.Equal(Istanbul, stats.TimeZoneId);
        Assert.Equal(Utc("2026-11-12T21:00:00Z"), stats.PeriodStartUtc);
    }

    [Fact]
    public async Task Day_InUtcUsesUtcCalendar()
    {
        var stats = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, "UTC");

        Assert.Equal(42, stats.TotalFocusedMinutes);
        Assert.Equal(100, stats.TotalTargetMinutes);
    }

    [Fact]
    public async Task Week_CountsEachTargetOnce()
    {
        var stats = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Week, Istanbul);

        Assert.Equal(87, stats.TotalFocusedMinutes);
        Assert.Equal(100, stats.TotalTargetMinutes);
        Assert.Equal(87, stats.FocusRate);
    }

    [Fact]
    public async Task AllTime_IncludesArchivedAndUnstudiedTargets()
    {
        var overall = await _service.GetStatsAsync(_userId);
        var category = Assert.Single(await _service.GetCategoryStatsAsync(_userId));

        Assert.Equal(87, overall.TotalFocusedMinutes);
        Assert.Equal(1099, overall.TotalTargetMinutes);
        Assert.Equal(Math.Round(87d / 1099 * 100, 2), overall.FocusRate);
        Assert.Equal(87, category.TotalFocusedMinutes);
        Assert.Equal(1099, category.TotalTargetMinutes);
    }

    [Fact]
    public async Task TargetChange_OnlyAffectsRate()
    {
        _main.TargetMinutes = 120;
        await _db.SaveChangesAsync();

        var stats = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, Istanbul);

        Assert.Equal(50, stats.TotalFocusedMinutes);
        Assert.Equal(160, stats.TotalTargetMinutes);
        Assert.Equal(31.25, stats.FocusRate);
    }

    [Fact]
    public async Task Archive_DoesNotChangePeriodStats()
    {
        var before = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, Istanbul);

        await _service.DeleteStudyAsync(_main.Id, _userId);
        var after = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, Istanbul);

        Assert.Equal(before.TotalFocusedMinutes, after.TotalFocusedMinutes);
        Assert.Equal(before.TotalTargetMinutes, after.TotalTargetMinutes);
        Assert.Equal(before.FocusRate, after.FocusRate);
    }

    [Fact]
    public async Task EmptyUser_ReturnsZeros()
    {
        var userId = (await TestData.AddUserAsync(_db)).Id;

        var day = await _service.GetPeriodStatsAsync(userId, ReportingPeriod.Day, Istanbul);
        var overall = await _service.GetStatsAsync(userId);

        Assert.Equal(0, day.TotalSessions);
        Assert.Equal(0, day.TotalStudies);
        Assert.Equal(0, day.TotalFocusedMinutes);
        Assert.Equal(0, day.TotalTargetMinutes);
        Assert.Equal(0, day.FocusRate);
        Assert.Equal(0, overall.TotalStudies);
        Assert.Equal(0, overall.FocusRate);
        Assert.Empty(await _service.GetCategoryStatsAsync(userId));
    }

    [Theory]
    [InlineData(200, 500, 250)]
    [InlineData(0, 60, 0)]
    [InlineData(10, 25, 250)]
    public async Task FocusRate_IsCalculatedPerUser(int targetMinutes, int focusedMinutes, double focusRate)
    {
        var userId = (await TestData.AddUserAsync(_db)).Id;
        var categoryId = (await TestData.AddCategoryAsync(_db, userId)).Id;
        var study = await AddStudyAsync(userId, categoryId, targetMinutes);
        await AddSessionsAsync((study, focusedMinutes, "2026-11-12T22:00:00Z"));

        var stats = await _service.GetPeriodStatsAsync(userId, ReportingPeriod.Day, Istanbul);

        Assert.Equal(focusedMinutes, stats.TotalFocusedMinutes);
        Assert.Equal(focusRate, stats.FocusRate);
    }

    [Fact]
    public async Task Week_StartsOnMonday()
    {
        await AddSessionsAsync(
            (_main, 1, "2026-11-15T20:59:59Z"),
            (_main, 2, "2026-11-15T21:00:00Z"),
            (_main, 3, "2026-11-22T21:00:00Z"));

        _clock.Now = Instant("2026-11-15T20:59:59Z");
        var sunday = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Week, Istanbul);
        _clock.Now = Instant("2026-11-15T21:00:00Z");
        var monday = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Week, Istanbul);

        Assert.Equal(88, sunday.TotalFocusedMinutes);
        Assert.Equal(2, monday.TotalFocusedMinutes);
    }

    [Fact]
    public async Task Day_CountsRepeatedDstHour()
    {
        await AddSessionsAsync((_main, 5, "2026-11-01T05:30:00Z"), (_main, 6, "2026-11-01T06:30:00Z"));
        _clock.Now = Instant("2026-11-01T12:00:00Z");

        var stats = await _service.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, "America/New_York");

        Assert.Equal(11, stats.TotalFocusedMinutes);
    }

    [Fact]
    public async Task DateRange_RejectsInvalidInput()
    {
        var unspecified = DateTime.SpecifyKind(Utc("2026-11-12T00:00:00Z"), DateTimeKind.Unspecified);

        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            _service.GetDateRangeStatsAsync(unspecified, Utc("2026-11-12T00:00:00Z"), _userId));
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            _service.GetDateRangeStatsAsync(Utc("2026-11-13T00:00:00Z"), Utc("2026-11-12T00:00:00Z"), _userId));
    }

    [Fact]
    public async Task CreateSession_UsesUtcClock()
    {
        var sessions = new StudySessionService(_db, _clock);

        var saved = await sessions.CreateSessionAsync(new CreateStudySessionDto { StudyId = _main.Id, FocusedMinutes = 9 }, _userId);

        Assert.Equal(_clock.Now.UtcDateTime, saved!.SessionDate);
        Assert.Equal(DateTimeKind.Utc, saved.SessionDate.Kind);
        _db.ChangeTracker.Clear();
        var stored = await _db.StudySessions.AsNoTracking().SingleAsync(s => s.Id == saved.Id);
        Assert.Equal(DateTimeKind.Utc, stored.SessionDate.Kind);
    }

    private async Task<Study> AddStudyAsync(int userId, int categoryId, int targetMinutes, bool archived = false)
    {
        var study = new Study
        {
            Title = "Study",
            TargetMinutes = targetMinutes,
            UserId = userId,
            CategoryId = categoryId,
            IsArchived = archived
        };
        _db.Studies.Add(study);
        await _db.SaveChangesAsync();
        return study;
    }

    private async Task AddSessionsAsync(params (Study Study, int Minutes, string Date)[] sessions)
    {
        _db.StudySessions.AddRange(sessions.Select(s => new StudySession
        {
            StudyId = s.Study.Id,
            UserId = s.Study.UserId,
            FocusedMinutes = s.Minutes,
            SessionDate = Utc(s.Date)
        }));
        await _db.SaveChangesAsync();
    }

    private static DateTimeOffset Instant(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);

    private static DateTime Utc(string value) => Instant(value).UtcDateTime;

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
