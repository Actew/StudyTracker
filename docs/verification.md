# Verification and CI

## One command

You need the .NET 10 SDK, PostgreSQL 18, and Node.js 24 (used in CI) or
Node.js 22.22.0+ on the 22.x line, matching the resolved frontend dependencies.
The test role must be allowed to create databases. Pass the connection through an environment variable and never commit the
password. Stop a running API or debugger before building.

```powershell
$env:STUDYTRACKER_TEST_CONNECTION = 'Host=localhost;Port=5433;Database=postgres;Username=<test-role>;Password=<local-password>'
./scripts/verify.ps1
```

The script builds the whole solution in `Release` (`-Configuration Debug` is also available).
The same script runs locally on Windows and on GitHub's Linux runner, and stops at the first
failing command.

In order, it restores the local EF tool and packages, checks indentation, namespace style and
unused usings, builds with warnings as errors, checks that migrations match the model, runs
the Swagger JavaScript check, runs the xUnit tests with `dotnet test`, then lints and builds the frontend.

To run only the tests:

```powershell
dotnet test --solution StudyTracker.API.slnx
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*AuthEndpointTests"
```

## Test coverage

The tests live in `tests/StudyTracker.API.Tests`.

| Folder | What is covered |
| --- | --- |
| `Api` | The API running in memory with `WebApplicationFactory`: register → login → refresh → logout, CSRF/cookies/CORS, login rate limit; category, study and session endpoints; archive → restore; user isolation; combined filtering, sorting and paging; statistics and time zones; ProblemDetails and Swagger contracts |
| `Services` | Password checks, email normalization, registration races, parallel failed logins, lockout, RememberMe, refresh expiry, parallel refresh races; archive rules and historical statistics; concurrent category delete/write races; UTC, user calendars, midnight/week/year boundaries, DST, empty data and focus rate |
| `Data` | Migrations match the model; archive, email and refresh token hash migrations keep data; the legacy duration migration is safe and can be rolled back and reapplied |
| `Errors` | ProblemDetails, status codes, log levels, cancellation and already-started responses; no database needed |

Database tests create **their own** `studytracker_test_<GUID>` database and drop only that one
when they finish. The in-memory API connects to the same test database and refuses to start if
it would connect anywhere else. No migration or test data ever touches the application database.

The combined query tests cover case-insensitive search with surrounding spaces, category,
completion and archive filters, ascending and descending sorting, stable ordering by id for
equal titles, first/second/empty pages and filtered totals. Another user's similar records
never show up.

## GitHub Actions

`.github/workflows/backend.yml` runs on every push, pull request and manual start. It uses .NET 10
and a temporary PostgreSQL 18 service on Linux. Its database password exists only for that
temporary service; no developer or production secrets are needed.

The workflow has read-only access to the repository and pins the actions it uses by commit.
Pushes and pull requests run the same verification script, and a new commit cancels the
running check for the same branch.

The workflow only tests; it does not deploy or run migrations against a real database. Making
the check required for merging needs a branch protection rule or ruleset.

References: [GitHub .NET build and test guide](https://docs.github.com/en/actions/tutorials/build-and-test-code/net),
[ASP.NET Core integration tests](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests).
