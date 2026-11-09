# Auth integration checks

Run against a **new disposable PostgreSQL database** whose name starts with
`studytracker_auth_test_`. Never use the application database. The runner refuses
any other database name or an existing migration history. It applies migrations,
creates test accounts, and starts/stops its own real API process with test-only keys.

```powershell
$env:STUDYTRACKER_AUTH_TEST_CONNECTION = 'Host=localhost;Port=5433;Database=studytracker_auth_test_example;Username=<test-user>;Password=<test-password>'
dotnet run --project tests/AuthChecks/AuthChecks.csproj
```

Coverage: registration token persistence, injected password hasher, failure count,
parallel failures, account-specific five-attempt/five-minute lockout, successful
login reset, lock expiration, RememberMe durations, refresh expiration/revocation,
and actual HTTP login rate limiting (429, Retry-After, untrusted forwarded headers).

Email checks also cover migration backfill for an existing account, normalized
registration values, case-insensitive login, surrounding whitespace at the service
boundary, duplicate HTTP registration, and concurrent equivalent registrations.

Provision a fresh test database for each run and remove it afterward. No development
connection string or user secrets are loaded by the runner. Test credentials and
tokens must not be printed or committed.
