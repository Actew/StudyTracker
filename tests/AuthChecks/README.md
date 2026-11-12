# Auth integration checks

Provide a local test PostgreSQL server with CREATE DATABASE permission. The runner
creates a unique `studytracker_auth_test_*` database, removes only that database in
`finally`, and never selects the application database. It applies migrations,
creates test accounts, and starts/stops its own real API process with test-only keys.

```powershell
$env:STUDYTRACKER_TEST_CONNECTION = 'Host=localhost;Port=5433;Database=postgres;Username=<test-user>;Password=<test-password>'
dotnet run --project tests/AuthChecks/AuthChecks.csproj
```

Coverage: registration token persistence, injected password hasher, failure count,
parallel failures, account-specific five-attempt/five-minute lockout, successful
login reset, lock expiration, RememberMe durations, refresh expiration/revocation,
and actual HTTP login rate limiting (429, Retry-After, untrusted forwarded headers).

Email checks also cover migration backfill for an existing account, normalized
registration values, case-insensitive login, surrounding whitespace at the service
boundary, duplicate HTTP registration, and concurrent equivalent registrations.

Database creation and cleanup are automatic for each run. No development
connection string or user secrets are loaded by the runner. Test credentials and
tokens must not be printed or committed.
