# StudyTracker API

[![Backend checks](https://github.com/Actew/StudyTracker.API/actions/workflows/backend.yml/badge.svg?branch=master)](https://github.com/Actew/StudyTracker.API/actions/workflows/backend.yml)

A study tracking backend built with **C# / .NET 10, ASP.NET Core, EF Core and PostgreSQL**.
Users create courses, record focused study sessions and see the total minutes studied per course.
The current deliverable is a local backend; a frontend and hosted deployment are not included yet.

## Features

- Authenticated REST endpoints, OpenAPI / Swagger UI and a PostgreSQL health check.
- One course has many study sessions, enforced by a relational foreign key.
- User ownership checks on categories, courses and sessions.
- DTO validation, bounded pagination and UTC session timestamps.
- Password hashing, normalized unique emails and login rate limiting / temporary lockout.
- Short-lived JWT access tokens; rotating HttpOnly, Secure refresh cookies and antiforgery validation.
- SHA-256 refresh-token hashes at rest and row-locked, single-use token rotation.
- Repeatable integration checks against a freshly migrated, disposable PostgreSQL database.

## Requirements

- .NET SDK 10; PostgreSQL 18 (local installation or Docker Compose).
- A trusted localhost HTTPS development certificate for running the API: `dotnet dev-certs https --trust`.
- Node.js 22+ for the Swagger interceptor check in `scripts/verify.ps1`.

## Run locally

Run the commands from the repository root. No credentials are committed.

For the existing Windows PostgreSQL installation on **5433**, use
[the Windows setup guide](DATABASE_SETUP.md).
The following Docker setup is an alternative for a fresh development environment;
keep one connection profile selected in User Secrets.

1. Start PostgreSQL. For a separate Docker database, copy `.env.example` to `.env`,
   choose your own password and run `docker compose up -d db`.
   The Docker database listens on **localhost:55433**, avoiding existing 5432/5433 databases.
   A local PostgreSQL installation works too; adjust the connection settings below.
2. Restore dependencies and configure secrets (PowerShell example):

```powershell
dotnet restore
dotnet tool restore
dotnet dev-certs https --trust
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=55433;Database=study_tracker_db;Username=studytracker"
dotnet user-secrets set "Database:Password" "<the-password-you-put-in-.env>"
$jwtKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
dotnet user-secrets set "Jwt:Key" "$jwtKey"
```

3. Apply the committed migrations and start the HTTPS profile:

```powershell
dotnet ef database update
dotnet run --launch-profile https
```

Open **https://localhost:7058/swagger/index.html**.
`GET https://localhost:7058/health` returns 200 when PostgreSQL is reachable; otherwise 503.
The API does not apply database migrations automatically at startup.

## Try the API in Swagger

1. `POST /api/Auth/register`: enter firstName, lastName, email, password and matching confirmPassword.
   The password must have at least 8 characters. Swagger fetches the CSRF token automatically.
2. Copy `accessToken` from the response. Click **Authorize** and paste only the token,
   **without** a `Bearer` prefix (Swagger adds it).
3. Create a category using `POST /api/Category`:

```json
{"categoryName":"Backend","categoryDescription":"Backend development"}
```

4. Use the returned category id to create a course with `POST /courses`:

```json
{"title":"C# and REST APIs","description":"Backend practice","targetMinutes":120,"categoryId":1}
```

5. Use the returned course id with `POST /study-sessions`:

```json
{"courseId":1,"focusedMinutes":25}
```

6. `GET /courses` shows `totalFocusedMinutes: 25`; `GET /study-sessions` shows the course relationship.
   IDs above are examples: always use the ids returned by your own requests.
   Creation responses return **201** and a resolvable **Location** header.

`POST /api/Auth/refresh` rotates the refresh cookie and returns a new access token.
`POST /api/Auth/revoke` revokes the refresh token and deletes its cookie (204).
Logout does not immediately invalidate an already issued JWT; it expires at `expiresAt`.
Swagger's Authorize token is not automatically replaced after refresh.

| Resource | Method | Purpose |
| --- | --- | --- |
| `/courses` | GET / POST | List / create courses |
| `/courses/{id}` | GET / PUT / DELETE | Details, update or archive a course |
| `/courses/{id}/restore` | POST | Restore an archived course |
| `/study-sessions` | GET / POST | List / create study sessions |
| `/study-sessions/{id}` | GET / DELETE | Read or delete a study session |
| `/api/Category` | GET / POST | List / create course categories |
| `/api/Auth/csrf` | GET | Obtain a CSRF request token |
| `/api/Auth/register`, `/api/Auth/login` | POST | Register / sign in |
| `/api/Auth/refresh`, `/api/Auth/revoke` | POST | Renew / end a session |
| `/health` | GET | Database connectivity |

Both list endpoints accept `?page=1&pageSize=20`; pageSize is 1–100 and page is 1–1,000,000.
Course responses also expose `isCompleted`. PUT /courses/{id} accepts title,
description, targetMinutes, categoryId and isCompleted; DELETE archives the course
and preserves its sessions. Existing compatibility routes and response shapes remain.
The legacy /api/StudySession list preserves complete history when no paging parameters
are supplied; pass page/pageSize to opt in. New clients should use the bounded /study-sessions list.
Titles are required (max 100 characters), descriptions max 500, target minutes and session
minutes 1–1440. Category names max 50 and descriptions max 200.
Invalid requests return 400; missing authentication 401; inaccessible resources 404;
excessive login requests 429 with Retry-After.

## Architecture and data model

```mermaid
erDiagram
    User ||--o{ Category : owns
    User ||--o{ Study : owns
    Category ||--o{ Study : groups
    Study ||--o{ StudySession : contains
    User ||--o{ StudySession : records
    User ||--o{ RefreshToken : owns
```

**Naming:** the public Course resource maps to the existing `Study` entity / `Studies` table.
`StudySession.StudyId` is exposed as `courseId` in the new API. This keeps existing data and
foreign keys intact instead of creating duplicate course tables. The naming adapter itself requires no schema change.
Focused minutes on both Course and Study APIs are calculated from sessions. The redundant Study column and input fields were removed through a guarded migration; see [the duration migration guide](docs/study-duration-migration.md).

Controllers handle HTTP; CourseService / StudySessionService / CategoryService handle the data operations;
EF Core persists entities; response DTOs exclude password hashes and navigation graphs.
See [category management and validation](docs/category-management.md) for category ownership,
field validation, deletion constraints and concurrent-write handling.
See [API compatibility](docs/api-compatibility.md) for the shared services and stable legacy contracts.
Earlier `/api/Study` and `/api/StudySession` routes remain for compatibility and are visible
in Swagger, including archive/statistics contracts. Daily/weekly statistics use DateRangeStatsDto.
Pass `?timeZoneId=Europe/Istanbul` for local calendar boundaries (default UTC); weeks start Monday.
See [the statistics rules](docs/statistics-rules.md) for the focus-rate target, archive policy,
UTC interval metadata and midnight/DST behavior.
See [the common error contract](docs/error-contract.md) for ProblemDetails, logging and OpenAPI rules.

## Security and frontend contract

Access tokens are sent as `Authorization: Bearer <token>`. Courses and sessions use bearer
authentication. Auth POST endpoints additionally require a valid `X-CSRF-TOKEN` header and
its paired cookie. Fetch `/api/Auth/csrf` first, then send the returned `csrfToken` in that header.
Refresh tokens never appear in JSON responses. Cookies require HTTPS.

A future frontend should keep access tokens in memory and send cookies using `credentials: "include"`.
Credentialed CORS is configured for `https://localhost:5173` in Development; production origins
must be explicitly configured. The frontend must use HTTPS and share the API's site.
See [the browser session contract](docs/session-contract.md) for response codes, CSRF,
cookie lifetime, refresh/logout behavior and request examples.
Refresh tokens are stored only as SHA-256 hashes. Rotation locks the existing row
inside a transaction so concurrent requests cannot both consume it. A consumed token
is rejected; this does not revoke every descendant session when replay is detected.
The upgrade preserves existing cookies; see [token migration and verification](docs/refresh-token-hardening.md).
This is a portfolio backend, not a claim of completed production security.

## Tests

Tests use xUnit and live in `tests/StudyTracker.API.Tests`. API tests run the app in memory
with `WebApplicationFactory`; database tests need a PostgreSQL server where the test role can
create databases. Tests create their own `studytracker_test_*` databases and drop them
afterward, so the application database is never touched.

```powershell
# Use a local test role with permission to CREATE DATABASE; never commit this value.
$env:STUDYTRACKER_TEST_CONNECTION = 'Host=localhost;Port=55433;Database=postgres;Username=studytracker;Password=<your-local-password>'
dotnet test --solution StudyTracker.API.slnx
```

The full local and GitHub check uses one script. It checks formatting, builds with warnings
as errors, verifies migration/model alignment, runs the Swagger interceptor check and the tests:

```powershell
./scripts/verify.ps1
```

See [verification and CI](docs/verification.md) for details.

## Troubleshooting

- **Connection refused / 5433:** start the intended PostgreSQL instance and check host/port.
  Opening pgAdmin alone does not start PostgreSQL.
- **Password authentication failed:** use the database role password; configure `Database:Password`.
- **Auth POST returns 400:** inspect CSRF header and cookies. Swagger configuration is served without caching and its script URL changes with each build; hard-refresh once if upgrading from an older version.
- **File locked on build:** stop the running API / Visual Studio debugger before rebuilding.
- **JWT startup error:** configure `Jwt:Key` with at least 32 UTF-8 bytes.

Do not commit `.env`, local connection passwords, JWT signing keys, cookies or database dumps.
