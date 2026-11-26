# API errors and OpenAPI contract

All complete HTTP error responses use `application/problem+json` rather than plain strings,
empty bodies or the former `{statusCode,message}` envelope. This includes request validation,
authentication, controller results, unexpected exceptions and otherwise-empty HTTP errors.
Successful JSON and empty 204 responses are not wrapped.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Kaynak bulunamadı.",
  "status": 404,
  "instance": "/courses/123",
  "traceId": "<request-correlation-id>"
}
```

The HTTP status and `status` agree. `detail` is optional. `instance` contains the path,
without query parameters. `traceId` correlates the response with server exception logs.
Responses are marked `Cache-Control: no-store`. Never make frontend decisions by comparing
translated titles or entire JSON bodies: use status and the field names in `errors`.

Input validation adds an `errors` dictionary (for example CategoryName, CategoryId, StudyId
or CourseId). Malformed JSON identifies its path, often `$`. CSRF failures can use a plain
ProblemDetails 400 without an errors dictionary; 400 therefore does not always mean a field
failed validation. Unknown/extra fields on strict Study input DTOs are also rejected with 400.

| Status | Meaning |
| --- | --- |
| 400 | Invalid input, invalid relation selection or invalid CSRF |
| 401 | Missing/invalid/expired authentication, missing identity claim, failed login/refresh |
| 403 | Authenticated identity lacks permission |
| 404 | Missing/inaccessible resource or nonexistent route |
| 405 | Unsupported method; Allow header is preserved |
| 409 | Existing email or a category that still has active/archived studies |
| 413 | Request body exceeds the server limit |
| 415 | Unsupported request content type |
| 429 | Login rate limit; Retry-After is preserved |
| 500 | Unexpected server failure; only a generic client message is returned |
| 503 | Database health check is unavailable |

## Exception behavior and logs

- Existing expected UnauthorizedAccessException / KeyNotFoundException / ArgumentException
  map to 401 / 404 / 400 and log at Warning without exposing exception text to clients.
- Framework BadHttpRequestException preserves its HTTP status (for example 400/413) and logs Warning.
- ArgumentNullException is treated as a programming error (500), not invalid client input.
- Unexpected failures log at Error with server-side exception diagnostics and the same trace id.
- A request cancelled by the client logs at Information and does not attempt to write JSON;
  the server can record 499 internally, but no deliverable error body is promised to a gone client.
- A server-side cancellation without RequestAborted is not mistaken for client cancellation.
- If a response already started, the failure is logged and rethrown so the server can terminate
  the incomplete response; middleware does not overwrite already-sent headers/body.
- Normal validation/controller 4xx results are expected outcomes, not synthetic server exceptions.
- Health check connectivity failure logs Warning; unexpected health-check failure logs Error.

There are no publicly exposed exception/debug endpoints. `ErrorMiddlewareTests` hosts the production
middleware in its own in-memory test server to exercise 500/log/cancellation behavior.

## OpenAPI / Swagger

ProblemDetails, validation shapes, traceId, success DTOs, 401 challenges and 429 Retry-After
headers are documented consistently. Bearer security is declared per protected operation;
login/register/CSRF and health remain anonymous in the specification. This does not remove
their CSRF protection or add a need to Authorize before login.

Study and StudySession compatibility endpoints are visible again so their full contracts,
including statistics, can be inspected. Both daily and weekly statistics return and document
DateRangeStatsDto: totalSessions, totalFocusedMinutes, totalStudies, focusRate,
totalTargetMinutes, timeZoneId, periodStartUtc, periodEndUtcExclusive.
Daily/weekly boundaries use the optional IANA timeZoneId query parameter (UTC by default).
See [the statistics rules](statistics-rules.md) for Monday weeks, DST, targets and archives.

## Verification

```powershell
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*ErrorMiddlewareTests"
# API tests additionally require the isolated PostgreSQL test connection described in README.
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*ErrorResponseTests" --filter-class "*SwaggerTests"
```

`ErrorMiddlewareTests` does not need a database. It tests HTTP statuses, media type, hidden exception
details, log severity, trace/path fields, unsupported method/type, success/204 preservation,
existing ProblemDetails, client cancellation and already-started responses.
`ErrorResponseTests` compares actual responses with the shared contract and `SwaggerTests` inspects OpenAPI success,
error, security, header and statistics schemas.
