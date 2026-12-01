# Login protection

The rules are defined in `Security/LoginProtection.cs`:

- 5 wrong passwords in a row lock the account for 5 minutes.
- While locked, even the correct password cannot sign in; existing sessions are not revoked.
- Requests during the lockout do not extend it.
- When the lockout expires a new sequence starts; a successful login resets the counter.
- A missing user, a wrong password and a locked account all return the same generic 401.
- `/api/Auth/login` allows 10 requests per minute per IP in a fixed window. Successful and
  failed logins both count. Further requests are not queued; they get 429 with `Retry-After`.

The account counter is stored in PostgreSQL. The login decision runs in a transaction with a
`FOR UPDATE` row lock, so parallel requests cannot overwrite each other's counter updates.
Password verification happens inside a short transaction. There are no artificial delays;
concurrent requests for the same account simply wait for the row lock.

The client's `X-Forwarded-For` header is not trusted. Behind a reverse proxy, configure
Forwarded Headers with the trusted proxy addresses only. The IP counter is kept in memory and
resets when the API restarts; with several API instances the IP limit should move to a shared
gateway or store. The account lockout is stored in the database, so it survives restarts.

This limits online guessing; it does not stop offline attacks on stolen password hashes.
Watch the limits in real use, since shared IPs and lockout abuse are possible.

## Schema and verification

The `AddLoginProtection` migration adds `Users.FailedLoginAttempts` (default 0) and
`Users.LockoutEndAt` (nullable UTC time). To check the values:

```sql
SELECT "Id", "FailedLoginAttempts", "LockoutEndAt" FROM public."Users";
```

After 5 wrong passwords for the same account, the correct password returns 401; it works again
after five minutes. Remember that the same IP may hit the 10-request window and get 429 first.

Tests: `tests/StudyTracker.API.Tests/Services/AuthServiceTests.cs` and `Api/AuthEndpointTests.cs`.
