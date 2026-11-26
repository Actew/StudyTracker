using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using StudyTracker.API.Models;

namespace StudyTracker.API.Tests.Infrastructure;

public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _adminConnectionString;

    private TestDatabase(string adminConnectionString, string connectionString, string name)
    {
        _adminConnectionString = adminConnectionString;
        ConnectionString = connectionString;
        Name = name;
    }

    public string Name { get; }

    public string ConnectionString { get; }

    public string? Password => new NpgsqlConnectionStringBuilder(ConnectionString).Password;

    public static async Task<TestDatabase> CreateAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("STUDYTRACKER_TEST_CONNECTION")
            ?? throw new InvalidOperationException(
                "Set STUDYTRACKER_TEST_CONNECTION to a PostgreSQL server where the user can create databases.");

        var builder = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres" };
        var adminConnectionString = builder.ConnectionString;
        var name = "studytracker_test_" + Guid.NewGuid().ToString("N");

        await ExecuteAsync(adminConnectionString, $"CREATE DATABASE {name}");

        builder.Database = name;
        return new TestDatabase(adminConnectionString, builder.ConnectionString, name);
    }

    public AppDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .AddInterceptors(interceptors)
            .Options);

    public async Task MigrateAsync(string? targetMigration = null)
    {
        await using var db = CreateContext();
        await db.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    public async ValueTask DisposeAsync()
    {
        await using (var connection = new NpgsqlConnection(ConnectionString))
            NpgsqlConnection.ClearPool(connection);

        await ExecuteAsync(_adminConnectionString, $"DROP DATABASE IF EXISTS {Name} WITH (FORCE)");
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
