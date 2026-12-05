# StudyTracker

[![Backend checks](https://github.com/Actew/StudyTracker/actions/workflows/backend.yml/badge.svg?branch=master)](https://github.com/Actew/StudyTracker/actions/workflows/backend.yml)

Study time tracker with an ASP.NET Core REST API and a React frontend. Users group their studies
into categories, log focused study sessions and get daily, weekly and per-category reports.

![StudyTracker dashboard](docs/dashboard.png)

There is no hosted demo yet; run it locally as described below.

## Highlights

- JWT access tokens; refresh tokens live in an HttpOnly cookie, rotate on every use and are stored as SHA-256 hashes
- CSRF protection, login rate limiting and temporary account lockout
- Every query is scoped to the signed-in user
- Search, filtering, sorting and pagination; reports follow the user's time zone, including DST changes
- Deleted sessions go to a trash and can be restored; every change is recorded in a history
- Errors are returned as ProblemDetails and documented in Swagger
- React + TypeScript frontend: sign-in, dashboard, studies with search and filters, categories, history and deleted sessions
- Integration tests with xUnit, `WebApplicationFactory` and a real PostgreSQL database, run in GitHub Actions on every push

## Tech stack

.NET 10 · ASP.NET Core · EF Core · PostgreSQL 18 · React · TypeScript · Vite · Tailwind CSS · xUnit · Swagger · Docker Compose · GitHub Actions

## Run locally

You need the .NET 10 SDK, Docker (or a local PostgreSQL 18) and a trusted development
certificate (`dotnet dev-certs https --trust`). No credentials are committed.

1. Copy `.env.example` to `.env`, choose a password and start the database. It listens on
   **localhost:55433**. To use an existing local PostgreSQL instead, see [the local PostgreSQL guide](docs/database-setup.md).

```powershell
docker compose up -d db
```

2. Set the two secrets and apply the migrations. The default connection in `appsettings.json`
   already points at the Docker database:

```powershell
dotnet tool restore
dotnet user-secrets set "Database:Password" "<the-password-you-put-in-.env>"
$jwtKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
dotnet user-secrets set "Jwt:Key" "$jwtKey"
dotnet ef database update
```

3. Start the API and open **https://localhost:7058/swagger/index.html**:

```powershell
dotnet run --launch-profile https
```

`GET /health` returns 200 when PostgreSQL is reachable, otherwise 503. Migrations are not
applied automatically at startup.

4. Start the frontend in a second terminal (Node.js 22+) and open **http://localhost:5173**.
   Vite forwards `/api` requests to the API, so the browser sees a single site:

```powershell
cd web
npm install
npm run dev
```

## Try the API in Swagger

1. `POST /api/Auth/register`: enter firstName, lastName, email, password and matching confirmPassword.
   The password must have at least 8 characters. Swagger fetches the CSRF token automatically.
2. Copy `accessToken` from the response. Click **Authorize** and paste only the token,
   **without** a `Bearer` prefix (Swagger adds it).
3. Create a category using `POST /api/Category`:

```json
{"categoryName":"Backend","categoryDescription":"Backend development"}
```

4. Use the returned category id to create a study with `POST /api/Study`:

```json
{"title":"C# and REST APIs","description":"Backend practice","targetMinutes":120,"categoryId":1}
```

5. Use the returned study id with `POST /api/StudySession`:

```json
{"studyId":1,"focusedMinutes":25}
```

6. `GET /api/Study` shows `totalFocusedMinutes: 25`; `GET /api/StudySession` shows the study relationship.
   IDs above are examples: always use the ids returned by your own requests.
   Creation responses return **201** and a resolvable **Location** header.

`POST /api/Auth/refresh` rotates the refresh cookie and returns a new access token.
`POST /api/Auth/revoke` revokes the refresh token and deletes its cookie (204).
Logout does not immediately invalidate an already issued JWT; it expires at `expiresAt`.
Swagger's Authorize token is not automatically replaced after refresh.

| Resource | Method | Purpose |
| --- | --- | --- |
| `/api/Study` | GET / POST | List (filter, search, sort) / create studies |
| `/api/Study/{id}` | GET / PUT / DELETE | Details, update or archive a study |
| `/api/Study/{id}/restore` | POST | Restore an archived study |
| `/api/Study/stats`, `/stats/today`, `/stats/week`, `/stats/categories` | GET | Reports |
| `/api/StudySession` | GET / POST | List / create study sessions |
| `/api/StudySession/{id}` | GET / DELETE | Read a study session or move it to the trash |
| `/api/StudySession/deleted` | GET | List sessions in the trash, most recently deleted first |
| `/api/StudySession/{id}/restore` | POST | Restore a session from the trash |
| `/api/Category` | GET / POST | List / create categories |
| `/api/Category/{id}` | GET / PUT / DELETE | Details, update or delete a category |
| `/api/History` | GET | Changes to categories, studies and sessions, newest first; `?subject=Category\|Study\|Session` filters |
| `/api/Auth/csrf` | GET | Obtain a CSRF request token |
| `/api/Auth/register`, `/api/Auth/login` | POST | Register / sign in |
| `/api/Auth/refresh`, `/api/Auth/revoke` | POST | Renew / end a session |
| `/health` | GET | Database connectivity |

`/api/Study` accepts `?pageNumber=1&pageSize=10` (page size 1–50) and `/api/StudySession`,
`/api/StudySession/deleted` and `/api/History` accept `?page=1&pageSize=20` (page size 1–100); the page number
is at most 1,000,000. DELETE archives a study and preserves its sessions. Deleted sessions stay
in the trash and do not count in totals or reports until restored.
Titles are required (max 100 characters), descriptions max 500, target minutes and session
minutes 1–1440. Category names max 50 and descriptions max 200.
Invalid requests return 400; missing authentication 401; inaccessible resources 404;
excessive login requests 429 with Retry-After.
Daily and weekly reports accept `?timeZoneId=Europe/Istanbul` (default UTC); weeks start on Monday.

## Architecture

```mermaid
erDiagram
    User ||--o{ Category : owns
    User ||--o{ Study : owns
    Category ||--o{ Study : groups
    Study ||--o{ StudySession : contains
    User ||--o{ StudySession : records
    User ||--o{ RefreshToken : owns
    User ||--o{ HistoryEntry : owns
```

Controllers handle HTTP, services (`StudyService`, `StudySessionService`, `CategoryService`,
`HistoryService`, `AuthService`) hold the business rules and EF Core handles persistence. Response DTOs never
expose password hashes or navigation properties. Focused minutes are always calculated from sessions.

More detail:

- [Statistics rules](docs/statistics-rules.md): focus rate, time zones, Monday weeks, DST
- [Category management](docs/category-management.md): ownership, validation, concurrent deletes
- [Error contract](docs/error-contract.md): ProblemDetails, logging, OpenAPI
- [Browser session contract](docs/session-contract.md): cookies, CSRF, refresh and logout
- [Study duration migration](docs/study-duration-migration.md) and [refresh token migration](docs/refresh-token-hardening.md)

## Security notes

- Access tokens are sent as `Authorization: Bearer <token>`. Refresh tokens only travel in an
  HttpOnly, Secure, SameSite=Strict cookie and never appear in JSON.
- Auth POST endpoints require an `X-CSRF-TOKEN` header from `GET /api/Auth/csrf`.
- Refresh tokens are stored as SHA-256 hashes. Rotation locks the token row, so two concurrent
  requests cannot both use the same token.
- CORS allows `https://localhost:5173` in Development; production origins must be set explicitly.
  A frontend should keep the access token in memory and send requests with `credentials: "include"`.
- Known limitation: reusing an old refresh token is rejected, but it does not revoke the other
  tokens of that session.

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

The full local and GitHub check uses one script (it also needs Node.js 22+). It checks formatting,
builds with warnings as errors, verifies migration/model alignment, runs the Swagger interceptor
check and the tests, then lints and builds the frontend:

```powershell
./scripts/verify.ps1
```

See [verification and CI](docs/verification.md) for details.

## Troubleshooting

- **Connection refused:** start the intended PostgreSQL instance and check the host and port.
  Opening pgAdmin alone does not start PostgreSQL.
- **Password authentication failed:** use the database role password; configure `Database:Password`.
- **Auth POST returns 400:** inspect CSRF header and cookies. Swagger configuration is served without caching and its script URL changes with each build; hard-refresh once if upgrading from an older version.
- **File locked on build:** stop the running API / Visual Studio debugger before rebuilding.
- **JWT startup error:** configure `Jwt:Key` with at least 32 UTF-8 bytes.

Do not commit `.env`, local connection passwords, JWT signing keys, cookies or database dumps.
