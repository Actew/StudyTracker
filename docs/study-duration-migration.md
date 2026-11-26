# Study duration: one source of truth

`StudySessions.FocusedMinutes` is now the only persisted source for actual study time.
`Study.FocusedMinutes` has been removed from the entity and database table.
Course and Study responses calculate `totalFocusedMinutes` by summing owned sessions;
an empty session history returns zero. Creating or editing study metadata cannot write a total.

## API changes

- CreateStudyDto and UpdateStudyDto no longer accept `focusedMinutes`.
- Unknown input fields on these two DTOs are rejected with 400, so old clients cannot
  silently assume a supplied total was saved. Record time using the session endpoint instead.
- StudyDto exposes `categoryId`, `categoryName` and `totalFocusedMinutes`.
  It no longer exposes a Category entity / navigation graph.
- Study creation, detail and lists return the same StudyDto contract.
- Session creation/deletion immediately affects totals in both the legacy Study API
  and the public Course API. No second total or synchronization job is maintained.
- Compatibility `/api/Study` endpoints are documented in Swagger alongside the public
  Course API; both use the same session-based duration source.

## Safe migration

Migration: `20261112084519_UseStudySessionsAsDurationSource`.

1. Stop old API processes before applying this schema change.
2. Back up the target database using `pg_dump -Fc` and verify its archive with `pg_restore --list`.
3. Audit legacy values before upgrading:

```sql
SELECT s."Id", s."FocusedMinutes" AS legacy_minutes,
       COUNT(ss."Id") AS session_count,
       COALESCE(SUM(ss."FocusedMinutes"), 0) AS session_minutes
FROM "Studies" s
LEFT JOIN "StudySessions" ss ON ss."StudyId" = s."Id"
GROUP BY s."Id", s."FocusedMinutes"
ORDER BY s."Id";
```

4. If any legacy value is nonzero (including negative values), review it manually.
   A legacy total might overlap existing sessions; adding it blindly could double count time.
   Do not guess session dates or assume the difference is missing time. Preserve the original
   audit and backup, confirm the intended history, record any reviewed sessions transactionally,
   and clear the reconciled legacy field only after that review.
5. Apply `dotnet ef database update`. The migration locks Studies for the duration of
   its transaction and refuses to drop the column if any nonzero value remains.
   A rejected migration rolls back and is not recorded as applied. Existing sessions are untouched.
6. Restart the new API version and verify Study / Course totals.

The local application database audit for this change found **zero Study rows**, so no
legacy minutes needed conversion. A verified local backup was taken before applying the migration.
Other environments are not assumed to have the same data; the guard applies everywhere.

Downgrade re-adds the old column with zero values; it does not remove session history or
copy totals back into the old field. Re-upgrading does not insert or duplicate sessions.

## Verification

With the local `STUDYTRACKER_TEST_CONNECTION` configuration described in README:

```powershell
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*MigrationTests" --filter-class "*StudyEndpointTests"
```

`MigrationTests` creates and removes its own `studytracker_test_*` database for each test.
It verifies refusal for positive/negative legacy totals, transaction rollback, preservation
of sessions, empty totals, downgrade and reapplication. `StudyEndpointTests` verifies the HTTP DTOs,
rejection of obsolete input, create/update responses and totals after session deletion.
