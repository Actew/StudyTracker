using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudyTracker.API.DTOs;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using StudyTracker.API.Tests.Infrastructure;

namespace StudyTracker.API.Tests.Services;

public sealed class ArchiveTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private AppDbContext _db = null!;
    private StudyService _studies = null!;
    private int _userId;
    private int _otherUserId;
    private int _categoryId;
    private int _studyId;

    public async ValueTask InitializeAsync()
    {
        _db = fixture.Database.CreateContext();
        _studies = new StudyService(_db);

        var user = await TestData.AddUserAsync(_db);
        var other = await TestData.AddUserAsync(_db);
        var category = await TestData.AddCategoryAsync(_db, user.Id, "Math");
        var study = new Study { Title = "Algebra", TargetMinutes = 60, CategoryId = category.Id, UserId = user.Id };
        _db.Studies.Add(study);
        await _db.SaveChangesAsync();
        _db.StudySessions.Add(new StudySession { StudyId = study.Id, UserId = user.Id, FocusedMinutes = 25 });
        await _db.SaveChangesAsync();

        (_userId, _otherUserId, _categoryId, _studyId) = (user.Id, other.Id, category.Id, study.Id);
    }

    public ValueTask DisposeAsync() => _db?.DisposeAsync() ?? ValueTask.CompletedTask;

    [Fact]
    public async Task Archive_OnlyWorksForOwner()
    {
        Assert.False(await _studies.DeleteStudyAsync(_studyId, _otherUserId));
        Assert.True(await _studies.DeleteStudyAsync(_studyId, _userId));
        Assert.True(await _studies.DeleteStudyAsync(_studyId, _userId));

        _db.ChangeTracker.Clear();
        Assert.True(await _db.Studies.AnyAsync(s => s.Id == _studyId && s.IsArchived));
        Assert.Equal(1, await _db.StudySessions.CountAsync(s => s.StudyId == _studyId));
    }

    [Fact]
    public async Task ArchivedStudy_IsHiddenFromActiveQueries()
    {
        await _studies.DeleteStudyAsync(_studyId, _userId);

        Assert.Equal(0, (await _studies.GetAllStudiesAsync(_userId, new())).TotalCount);
        Assert.Null(await _studies.GetStudyByIdAsync(_studyId, _userId));
        Assert.Equal(0, (await _studies.GetAllStudiesAsync(_userId, new() { CategoryId = _categoryId })).TotalCount);
        Assert.Equal(0, (await _studies.GetAllStudiesAsync(_userId, new() { IsCompleted = false })).TotalCount);
    }

    [Fact]
    public async Task ArchivedList_SupportsSearchAndIsPerUser()
    {
        await _studies.DeleteStudyAsync(_studyId, _userId);

        var archived = await _studies.GetAllStudiesAsync(_userId, new() { IsArchived = true, Search = "ALG" });

        Assert.Equal(1, archived.TotalCount);
        Assert.True(archived.Items.Single().IsArchived);
        Assert.Equal(0, (await _studies.GetAllStudiesAsync(_otherUserId, new() { IsArchived = true })).TotalCount);
    }

    [Fact]
    public async Task ArchivedStudy_IsReadOnly()
    {
        var sessions = new StudySessionService(_db);
        await _studies.DeleteStudyAsync(_studyId, _userId);

        var update = new UpdateStudyDto { Title = "Changed", TargetMinutes = 60, CategoryId = _categoryId };
        Assert.Equal(StudyUpdateResult.NotFound, await _studies.UpdateStudyAsync(_studyId, update, _userId));
        Assert.Null(await sessions.CreateSessionAsync(new() { StudyId = _studyId, FocusedMinutes = 10 }, _userId));
        Assert.Single(await sessions.GetPageAsync(_userId, 1, 20));
    }

    [Fact]
    public async Task Archive_KeepsStatistics()
    {
        var overall = await _studies.GetStatsAsync(_userId);
        var daily = await _studies.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, "UTC");

        await _studies.DeleteStudyAsync(_studyId, _userId);

        var overallAfter = await _studies.GetStatsAsync(_userId);
        var dailyAfter = await _studies.GetPeriodStatsAsync(_userId, ReportingPeriod.Day, "UTC");
        Assert.Equal(overall.TotalStudies, overallAfter.TotalStudies);
        Assert.Equal(overall.TotalFocusedMinutes, overallAfter.TotalFocusedMinutes);
        Assert.Equal(overall.FocusRate, overallAfter.FocusRate);
        Assert.Equal(daily.TotalStudies, dailyAfter.TotalStudies);
        Assert.Equal(daily.TotalFocusedMinutes, dailyAfter.TotalFocusedMinutes);
        Assert.Equal(25, (await _studies.GetCategoryStatsAsync(_userId)).Single().TotalFocusedMinutes);
    }

    [Fact]
    public async Task CategoryWithArchivedStudy_CannotBeDeleted()
    {
        await _studies.DeleteStudyAsync(_studyId, _userId);

        Assert.Equal(CategoryDeleteResult.InUse, await new CategoryService(_db).DeleteAsync(_categoryId, _userId));

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            _db.Database.ExecuteSqlAsync($"""DELETE FROM "Categories" WHERE "Id" = {_categoryId}"""));
        Assert.Contains(error.SqlState, new[] { PostgresErrorCodes.ForeignKeyViolation, PostgresErrorCodes.RestrictViolation });
    }

    [Fact]
    public async Task Restore_OnlyWorksForOwner()
    {
        await _studies.DeleteStudyAsync(_studyId, _userId);

        Assert.False(await _studies.RestoreStudyAsync(_studyId, _otherUserId));
        Assert.False(await _studies.RestoreStudyAsync(int.MaxValue, _userId));
        Assert.True(await _studies.RestoreStudyAsync(_studyId, _userId));
        Assert.True(await _studies.RestoreStudyAsync(_studyId, _userId));

        Assert.Equal(1, (await _studies.GetAllStudiesAsync(_userId, new())).TotalCount);
        Assert.NotNull(await new StudySessionService(_db).CreateSessionAsync(
            new() { StudyId = _studyId, FocusedMinutes = 10 }, _userId));
    }
}
