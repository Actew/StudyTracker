# Archive checks

These are executable PostgreSQL integration checks. They test migrations, archive/restore,
ownership, active and archived lists, preserved session statistics, and category deletion protection.
They never load the application's connection string or user secrets.

Use a local test PostgreSQL server with CREATE DATABASE permission. The runner
creates a unique `studytracker_archive_test_*` database and removes only that database
in `finally`, including when a check fails.

```powershell
$env:STUDYTRACKER_TEST_CONNECTION = 'Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=<test-password>'
dotnet run --project tests/ArchiveChecks/ArchiveChecks.csproj
```

Successful execution ends with `All archive checks passed.` Database creation
and cleanup are automatic for each run.
