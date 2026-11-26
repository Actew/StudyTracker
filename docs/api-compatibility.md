# API compatibility

New clients use `/courses`, `/courses/{id}` and `/study-sessions`. Course detail includes
`isCompleted`; course update, archive and restore are available under the same resource.
Categories remain `/api/Category`; reports and advanced filtering remain `/api/Study`.
Existing routes are supported throughout this change; no endpoint is removed.

Course creation and the original Study creation delegate to the same StudyService
rules: ownership, category existence, UTC creation and foreign-key handling.
The Course adapter retains its existing trimming; legacy Study text fields retain
their existing storage semantics.
Both session APIs use one service query/projection with stable date/ID ordering.
Controllers handle HTTP mapping; they do not query the session DbContext directly.

The original `/api/Study` keeps its PagedResult envelope, pageNumber/pageSize names,
defaults and size cap. A pageNumber above 1,000,000 now returns 400 instead of risking
an overflowing database offset. The existing `/courses` list remains a JSON array,
with page/pageSize names and its existing 100-row maximum.

For backwards compatibility, `/api/StudySession` without query parameters still
returns full history. Sending page or pageSize opts into bounded pagination. This
legacy unbounded default remains compatibility debt; it must not be removed until
existing callers migrate. `/study-sessions` always applies bounded pagination.
The regression suite checks both defaults with more than twenty sessions.

No existing connection string, database name, port or previous migration is changed.
