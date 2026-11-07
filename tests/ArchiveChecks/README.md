# Archive checks

These are executable PostgreSQL integration checks. They test migrations, archive/restore,
ownership, active and archived lists, preserved session statistics, and category deletion protection.
They never load the application's connection string or user secrets.

Use a **new disposable PostgreSQL database** whose name starts with
`studytracker_archive_test`. The runner refuses a database with existing migrations.

```powershell
$env:STUDYTRACKER_ARCHIVE_TEST_CONNECTION = 'Host=localhost;Port=5432;Database=studytracker_archive_test;Username=postgres;Password=<test-password>'
dotnet run --project tests/ArchiveChecks/ArchiveChecks.csproj
```

Successful execution ends with `All archive checks passed.` The database contains only test
data afterward. Provision a new disposable database before running the suite again.
