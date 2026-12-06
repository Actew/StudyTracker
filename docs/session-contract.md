# Browser session contract

This contract describes the API's cookie/authentication behavior and the React app in
`web/`. Local development uses Vite's same-origin proxy. An HTTPS production deployment
and direct cross-origin HTTPS clients have separate requirements below.

## Tokens and cookies

| Value | Client storage | Lifetime / behavior |
| --- | --- | --- |
| Access token | Frontend memory, never localStorage | `expiresAt` in the auth response; send as Bearer on protected API requests |
| Refresh token | API's HttpOnly, Secure, host-only cookie | 1 day for RememberMe=false, 30 days for true; registration defaults to 1 day |
| CSRF cookie | HttpOnly, Secure, host-only cookie | Paired with the CSRF request token; browser manages it |
| CSRF request token | Frontend memory | Obtain from GET /api/Auth/csrf; send in X-CSRF-TOKEN on every Auth POST |

Both cookies use `SameSite=Strict`, `Path=/`, no Domain attribute and `__Host-` names.
The frontend never reads or writes either cookie directly. A refresh response rotates the token
and cookie but preserves the absolute session expiry. There is no sliding extension beyond
the original 1/30-day lifetime. RememberMe=false still has a persistent one-day cookie;
it is not a guarantee of logout when the browser closes. Registration has no RememberMe option.

Auth responses use `Cache-Control: no-store`. JWT validation has no additional clock-skew
grace period. Server clocks must be synchronized. On logout, the refresh token is revoked and
its cookie is deleted; an already issued access token remains valid until its own expiration.

## CORS and HTTPS

### Bundled local frontend: same-origin Vite proxy

The API HTTPS launch profile listens on `https://localhost:7058`. Vite serves the frontend
at `http://localhost:5173` by default; use the URL Vite prints if that port is occupied.
`web/src/api.ts` makes relative `/api/...` requests. `web/vite.config.ts` forwards those
requests to the HTTPS API, so the browser talks to one origin and API CORS is not involved.
The browser's default same-origin fetch credentials apply to these requests.

The proxy uses `secure: false` to skip verification of the upstream development certificate.
This does not remove the API cookie's Secure flag or disable CSRF validation. It is a local
development proxy setting, not an HTTPS production deployment configuration. The current CI
asserts cookie flags through API tests and lints/builds the frontend; it does not run an
automated browser test of the HTTP localhost proxy login flow.

### Direct cross-origin frontend

The API's configured development CORS origin is **`https://localhost:5173`**, as defined in
`appsettings.Development.json`. This allowlist is for a client calling the API origin directly,
not for the bundled Vite proxy. `http://localhost:5173` is not in that API CORS allowlist.
Direct cross-origin requests need `credentials: "include"` and an allowed HTTPS origin.
Swagger is served from the API origin and needs no cross-origin exception.

### Production deployment contract

Use HTTPS for the browser-facing application and API. Use an API on the same site, such as
`https://api.example.com` with `https://app.example.com`, or a same-origin reverse proxy.
The repository currently provides local setup rather than a hosted deployment.

Origins are configured in `Frontend:AllowedOrigins`. In production there are no default
cross-origin permissions. Configure explicit HTTPS origins when using CORS, for example:

```text
Frontend__AllowedOrigins__0=https://app.example.com
```

A frontend and API on different registrable domains require a new cookie/deployment design;
adding the frontend to CORS alone does not override SameSite=Strict.
Origins cannot contain wildcards, credentials, URL paths or trailing slashes.
Credentialed responses permit only configured origins. Retry-After is exposed to JavaScript.
CORS controls browser access to responses; CSRF validation is still required for Auth POSTs.

## Responses

| Request / condition | Status | Frontend behavior |
| --- | --- | --- |
| Register or login succeeds | 200 | Keep accessToken and user in memory; browser saves refresh cookie |
| Duplicate normalized email | 409 | Show registration error |
| Invalid input or missing/invalid CSRF | 400 | Read validation errors; fix input or obtain a fresh CSRF token |
| Wrong password, unknown account or temporary lockout | 401 | Show the same generic login failure |
| Access token missing, invalid or expired | 401 | Try one coordinated refresh, then retry original protected request once |
| Refresh succeeds | 200 | Replace in-memory access token; cookie rotates automatically |
| Refresh cookie missing, invalid, expired or revoked | 401 | Clear frontend auth state and show login; invalid cookie is deleted |
| Logout, including repeated logout | 204 | Clear frontend auth state; do not parse a JSON body |
| Valid identity lacks permission | 403 | Show permission error; do not loop on refresh |
| Too many login attempts | 429 | Honor Retry-After seconds; do not retry immediately |

Expected auth failures and Bearer challenges use `application/problem+json` with
`type`, `title`, `status` and optional `detail`. Model validation can additionally include
an `errors` dictionary keyed by field. Trace identifiers may differ between requests;
frontend decisions must use status, not exact text comparison.
Unexpected errors also follow the common ProblemDetails contract; internal exception details remain server-side.

Successful auth JSON:

```json
{
  "accessToken": "<jwt>",
  "expiresAt": "2026-11-12T12:00:00Z",
  "user": { "id": 1, "firstName": "Demo", "lastName": "User", "email": "demo@example.com" }
}
```

`refreshToken` and its expiry are never included in the JSON response.

## Frontend request example

```javascript
const api = ""; // Relative URLs, matching the bundled frontend and its Vite proxy.

async function authPost(action, body) {
  const csrfResponse = await fetch(`${api}/api/Auth/csrf`, {
    credentials: "include",
    cache: "no-store"
  });
  if (!csrfResponse.ok) throw new Error("CSRF token could not be obtained");
  const { csrfToken } = await csrfResponse.json();
  const headers = { "X-CSRF-TOKEN": csrfToken };
  if (body !== undefined) headers["Content-Type"] = "application/json";

  // Auth requests use cookies, without a Bearer header. The token request and
  // POST therefore share the same anonymous claims context for CSRF validation.
  return fetch(`${api}/api/Auth/${action}`, {
    method: "POST",
    credentials: "include",
    headers,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
}
```

This example explicitly includes credentials; the bundled client uses the default
same-origin fetch behavior. A separate HTTPS cross-origin client can set `api` to
`https://localhost:7058` and must keep `credentials: "include"` with an allowed origin.

Use `authPost("login", {email, password, rememberMe})`, `authPost("refresh")` and
`authPost("revoke")`. Inspect `response.ok` / `response.status` before reading JSON.
Obtain a fresh CSRF request token after changing the authentication context.

On page reload, start with an empty access token and call refresh to restore a valid session.
Coordinate concurrent refresh attempts through a single shared Promise. Do not automatically
refresh in response to a 401 from login or refresh itself, and never create an infinite retry loop.
If a refresh fails, clear user/access-token state and return to login. On logout, do not claim
server revocation succeeded if a network or 5xx failure prevented it; permit a retry.

## Verification and limits

`AuthEndpointTests` covers trusted/untrusted CORS preflights, exposed error headers,
cookie flags, JWT expiry, ProblemDetails responses, rotation, logout, account lockout
and 429 / Retry-After. `tests/swagger-interceptor.mjs` exercises
Swagger's JSON loader and rejects stale/broken interceptor patterns.
These are backend HTTP checks, not a completed cross-origin frontend browser E2E suite.
Refresh tokens are stored as SHA-256 hashes. Rotation locks the source token row
and checks expiry/revocation after acquiring the lock, so one source issues at most
one successor. Expiry remains absolute. The consumed token returns 401 if reused;
full token-family revocation on replay remains a separate follow-up. See
[the migration guide](refresh-token-hardening.md).

References: [Microsoft CORS](https://learn.microsoft.com/en-us/aspnet/core/security/cors?view=aspnetcore-10.0),
[MDN cookie behavior](https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/Cookies).
