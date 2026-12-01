# Using a local PostgreSQL install

The Docker setup in the README is the easiest way to run the database. If you already have
PostgreSQL 18 installed, point the API at it with user secrets instead:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=study_tracker_db;Username=postgres"
dotnet user-secrets set "Database:Password" "<your-password>"
```

Use your own host, port and user. Never put the password in `appsettings.json`.

## Starting the server

If PostgreSQL is not registered as a Windows service, start and check it with `pg_ctl`:

```powershell
& "$env:ProgramFiles\PostgreSQL\18\bin\pg_ctl.exe" start -D "$env:LOCALAPPDATA\PostgreSQL\18\data" -l "$env:LOCALAPPDATA\PostgreSQL\18\server.log"
& "$env:ProgramFiles\PostgreSQL\18\bin\pg_ctl.exe" status -D "$env:LOCALAPPDATA\PostgreSQL\18\data"
```

The port and network settings are stored in `postgresql.conf` in the data folder.

## Migrations

Check that EF Core targets the database you expect:

```powershell
dotnet ef dbcontext info -- --environment Development
```

Then apply the migrations:

```powershell
dotnet ef database update -- --environment Development
```

Back up the database before applying migrations to existing data, and keep backups and
passwords out of Git.
