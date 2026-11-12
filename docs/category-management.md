# Category management and validation

CategoryController handles HTTP only. ICategoryService / CategoryService owns database access,
ownership checks, normalization, timestamps and deletion rules. No repository layer is added
on top of EF Core. Cancellation tokens flow from HTTP requests into category queries/writes.

## Input and output

CreateCategoryDto and UpdateCategoryDto both require `categoryName` (max 50 characters).
Null, empty and whitespace-only names return field-level validation errors with status 400.
`categoryDescription` is optional (max 200 characters). The model and both input DTOs share
CategoryLimits constants so their limits cannot drift independently.

Limits apply to incoming text before trimming. Accepted names/descriptions are trimmed.
Omitted, null or whitespace-only descriptions are stored as an empty string. Name comparison
is not case-normalized and duplicate names are still allowed; no new uniqueness rule is introduced.

Category responses contain only `id`, `categoryName` and `categoryDescription`.
EF entities, owner identifiers, navigation properties and password data are not returned.
Lists are ordered by name then id; creation/update timestamps use UTC.

## HTTP contract

| Action / condition | Result |
| --- | --- |
| GET /api/Category | 200, current user's category DTOs |
| GET /api/Category/{id} | 200 DTO or 404 ProblemDetails |
| POST /api/Category | 201 DTO with resolvable Location header |
| PUT /api/Category/{id} | 204 or 404 ProblemDetails |
| DELETE /api/Category/{id}, no studies | 204 |
| DELETE category with active or archived studies | 409 ProblemDetails |
| Invalid input or nonpositive category id | 400 ValidationProblemDetails |
| Missing/invalid access token | 401 ProblemDetails |

A category belonging to another user behaves like a nonexistent category (404).
Deleting an already deleted category also returns 404; category deletion is not the
same contract as repeatable auth logout, which returns 204.

When creating a Course/Study or updating a Study, missing and foreign categories produce
400 with an `errors.CategoryId` entry. A missing, archived or foreign Study update produces
404 before evaluating its category selection. This prevents disclosure of another user's data.
Rejected category selection does not partially update the study.

## Relational integrity and concurrent requests

Category deletion checks all related studies, including archived ones. The existing PostgreSQL
RESTRICT foreign key remains the final protection. If a study is inserted after the pre-check,
the service maps the FK violation to InUse (HTTP 409) and clears the pending deletion state.
If a category disappears between a Course/Study category check and SaveChanges, the FK
failure maps to invalid category (HTTP 400). A row removed during update/delete maps to
NotFound rather than a generic 500. Unrelated database failures are not hidden.

No schema changes or migration are required: DTO/service changes preserve the existing
50/200 database limits and relational constraints.

## Tests

ApiChecks verifies category length boundaries, field errors, trimming, null descriptions,
CRUD / Location, ownership, active/archived deletion protection and Study error distinctions.
ArchiveChecks also verifies history and database restriction behavior.

With a configured local `STUDYTRACKER_TEST_CONNECTION`, run:

```powershell
dotnet run --project tests/ApiChecks/ApiChecks.csproj
dotnet run --project tests/CategoryChecks/CategoryChecks.csproj
```

CategoryChecks creates its own `studytracker_category_test_*` database and removes it afterward.
It uses independent connections and SaveChanges interceptors to insert/delete rows exactly
between the pre-check and write, so race handling is tested without timing-dependent sleeps.
It covers concurrent study creation, category deletion during Course/Study creation and update,
and category disappearance during update/delete.
