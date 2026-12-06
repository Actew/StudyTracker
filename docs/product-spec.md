# StudyTracker product specification

This document describes the implemented product, not a proposed feature roadmap. Rules are
checked against the linked services, controllers, models, frontend and existing tests.
Detailed technical contracts remain in their existing documents.

## Purpose and current scope

StudyTracker lets a signed-in user organize studies into categories, manually record focused
minutes, review daily/weekly/category reports, archive studies, restore trashed sessions and
read an operation history. The React app exposes register, login, dashboard, studies,
categories, history and deleted-session pages. Its protected layout requires a signed-in user.

Sources: [frontend routes](../web/src/App.tsx), [frontend pages](../web/src/pages),
[controllers](../Controllers), [services](../Services).

## Core flows and acceptance criteria

| ID | Flow | Expected outcome | Existing evidence |
| --- | --- | --- | --- |
| AC-01 | Register, then log in | Registration creates a user/session. Case-normalized duplicate email returns 409; case-insensitive login works. | [AuthEndpointTests](../tests/StudyTracker.API.Tests/Api/AuthEndpointTests.cs), [AuthServiceTests](../tests/StudyTracker.API.Tests/Services/AuthServiceTests.cs) |
| AC-02 | Refresh and sign out | Refresh consumes the old token and preserves the absolute expiry; two concurrent refreshes yield at most one successor. Logout returns 204; a later refresh fails with 401. An issued access token expires separately. | [AuthServiceTests](../tests/StudyTracker.API.Tests/Services/AuthServiceTests.cs), [AuthEndpointTests](../tests/StudyTracker.API.Tests/Api/AuthEndpointTests.cs), [session contract](session-contract.md) |
| AC-03 | Create a category and study | A study requires a category owned by the current user. Invalid/missing/foreign category selection returns 400. A category with active or archived studies cannot be deleted (409). | [CategoryEndpointTests](../tests/StudyTracker.API.Tests/Api/CategoryEndpointTests.cs), [StudyEndpointTests](../tests/StudyTracker.API.Tests/Api/StudyEndpointTests.cs), [category rules](category-management.md) |
| AC-04 | Record 25 focused minutes | For the owner's active study, POST /api/StudySession returns 201 and a readable Location. With no other sessions, its study total becomes 25. A missing/foreign/archived study is rejected with 400. | [StudySessionEndpointTests](../tests/StudyTracker.API.Tests/Api/StudySessionEndpointTests.cs), [OwnershipTests](../tests/StudyTracker.API.Tests/Api/OwnershipTests.cs), [ArchiveTests](../tests/StudyTracker.API.Tests/Services/ArchiveTests.cs) |
| AC-05 | Find studies | Search, category, completion and archive filters compose with sorting/paging. Equal sort keys use ID for stable ordering; totals describe the filtered set. | [StudyEndpointTests](../tests/StudyTracker.API.Tests/Api/StudyEndpointTests.cs), [StudyService](../Services/StudyService.cs) |
| AC-06 | Archive and restore a study | Archive hides it from active list/detail and blocks metadata updates/new sessions, while preserving non-deleted session history and report totals. Restore makes it active again. | [ArchiveTests](../tests/StudyTracker.API.Tests/Services/ArchiveTests.cs), [StudyEndpointTests](../tests/StudyTracker.API.Tests/Api/StudyEndpointTests.cs) |
| AC-07 | Trash and restore a 25-minute session | Delete returns 204, adds a trash entry and removes its 25 minutes from totals. Restore returns 204, makes the session readable again and restores the 25 minutes to its original period. | [StudySessionEndpointTests](../tests/StudyTracker.API.Tests/Api/StudySessionEndpointTests.cs), [StudySessionService](../Services/StudySessionService.cs) |
| AC-08 | Read operation history | Category/study/session operations appear newest first. Subject filtering and paging work; unchanged/rejected operations do not add history entries. | [HistoryEndpointTests](../tests/StudyTracker.API.Tests/Api/HistoryEndpointTests.cs), [HistoryService](../Services/HistoryService.cs) |
| AC-09 | Access another user's data | Lists, trash, history and reports expose only the current user's data. Foreign resource reads/changes return 404; foreign relationship selection returns 400. | [OwnershipTests](../tests/StudyTracker.API.Tests/Api/OwnershipTests.cs) |
| AC-10 | Request local-day/week reports | UTC instants are grouped into the requested IANA calendar, with Monday weeks, inclusive starts/exclusive ends and DST handling. Empty results return zero totals. | [StatisticsTests](../tests/StudyTracker.API.Tests/Services/StatisticsTests.cs), [ReportingCalendarTests](../tests/StudyTracker.API.Tests/Services/ReportingCalendarTests.cs), [statistics rules](statistics-rules.md) |

## Study archive and session trash

These are separate states: `Study.IsArchived` controls study availability;
`StudySession.DeletedAt` controls session visibility and contribution to reports.

| Operation / condition | Current result |
| --- | --- |
| Archive an owned study, including an already archived one | 204; sessions and their trash states are preserved. An unchanged archive adds no second history entry. |
| Restore an owned study, including an already active one | 204; trashed sessions stay trashed. An unchanged restore adds no second history entry. |
| Delete a visible owned session | 204; set DeletedAt, hide its detail/list entry, exclude its minutes, record Deleted history. |
| Delete an already trashed, missing or foreign session | 404. |
| Restore a trashed owned session | 204; clear DeletedAt, retain minutes and original SessionDate, record Restored history. |
| Restore an already visible owned session | 204 with no additional Restored history. |
| Restore a missing or foreign session | 404. |
| Trash or restore an existing owned session whose study is archived | Allowed; the study remains archived. This does not permit logging a new session on that study. |

Sources: [StudyService](../Services/StudyService.cs),
[StudySessionService](../Services/StudySessionService.cs),
[session controller](../Controllers/StudySessionController.cs),
[global session query filter](../Data/AppDbContext.cs). The combined archived-parent/session-restore
case and repeated active-session restore are source-verified behaviors; the current suite has
no dedicated tests for those combinations. Other archive/trash flows are covered by the tests above.

## History semantics

History is an operation summary, not a full before/after audit or a source for restoring data.
Each response has a history-entry ID, subject, action, title at operation time, optional minutes
and UTC creation time. The stored owner scopes access. Entries sort by CreatedAt descending,
then ID descending; `subject=Category|Study|Session` filters by subject.

Recorded actions:

- Category: Created, Updated, Deleted; an unchanged update adds no history entry.
- Study: Created, Updated, Completed, Archived, Restored. A change from incomplete to complete
  uses Completed; other changes use Updated. An unchanged update adds no entry.
- Session: Logged, Deleted, Restored, with the session's focused minutes.

Services save a domain change and its history entry together. Names remain readable after
category deletion because history stores a title copy. Old/new field values, previous target
snapshots and a complete historical entity version are not stored in HistoryEntry.

Sources: [history model](../Models/HistoryEntry.cs), [history DTO](../DTOs/HistoryEntryDto.cs),
[CategoryService](../Services/CategoryService.cs), [StudyService](../Services/StudyService.cs),
[StudySessionService](../Services/StudySessionService.cs), [HistoryEndpointTests](../tests/StudyTracker.API.Tests/Api/HistoryEndpointTests.cs).

## Duration, reports and validation

Focused totals come only from non-deleted sessions; create/update study inputs cannot set them.
Targets and single-session minutes are 1-1440. Study titles are required (max 100), study
descriptions max 500; category names are required (max 50), category descriptions max 200.
Category text is trimmed; duplicate category names are currently allowed.

Period focus rate is minutes divided by the current targets of distinct studies with a
non-deleted session in that period, multiplied by 100. Overall/category target totals include
all owned studies in scope, including archived studies and studies with no sessions. Zero target
means 0%; rates may exceed 100%. Target edits can change historical rates. This is not a daily
plan-completion metric. A session's minutes belong to its recorded instant, not a start/end range.

The frontend supplies the browser's time zone for daily/weekly reports. The API defaults to UTC
if none is supplied; invalid IANA values return 400. Details and boundaries are defined in
[statistics rules](statistics-rules.md); field/ownership rules are in
[category management](category-management.md) and the [input DTOs](../DTOs).
Sources also include [frontend time zone](../web/src/format.ts),
[dashboard requests](../web/src/pages/DashboardPage.tsx) and [StudyService](../Services/StudyService.cs).

## Authentication, delivery and current limits

Access tokens stay in frontend memory. Refresh tokens are hashed in the database and sent
only in HttpOnly, Secure cookies; Auth POSTs require CSRF. RememberMe chooses an absolute
1-day or 30-day refresh lifetime; registration defaults to 1 day. Replay is rejected without
revoking the whole token family. See the [session contract](session-contract.md),
[refresh-token rules](refresh-token-hardening.md), [AuthService](../Services/AuthService.cs),
[auth controller](../Controllers/AuthController.cs) and [frontend auth client](../web/src/api.ts).

The current product has manual duration entry, not a running timer, daily-plan model,
start/end-time session splitting, or a permanent-session-delete endpoint. Study completion
is an editable flag, independent of archiving. There is no endpoint for editing the minutes
of an existing session. Sources: [Study](../Models/Study.cs), [StudySession](../Models/StudySession.cs),
[study controller](../Controllers/StudyController.cs) and [session controller](../Controllers/StudySessionController.cs).

The repository provides local setup, not a hosted demo. The bundled Vite proxy and optional
direct cross-origin HTTPS setup are distinguished in the [session contract](session-contract.md#cors-and-https).
Common HTTP failures are defined by the [error contract](error-contract.md); test execution
and CI scope are defined by [verification](verification.md). Existing test files are cited as
evidence, not as a claim that every frontend browser flow has automated E2E coverage.
