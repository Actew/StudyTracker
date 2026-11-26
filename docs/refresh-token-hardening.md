# Refresh token storage and rotation

The database stores `RefreshTokens.TokenHash` (uppercase SHA-256 hex), never newly
issued raw refresh values. The browser contract is unchanged: HttpOnly/Secure cookie,
CSRF on auth POSTs, access token in JSON and absolute session expiry.

## Upgrade an existing database

1. Stop the API and back up the intended database using `pg_dump -Fc`.
2. Check the target: `dotnet ef dbcontext info -- --environment Development`.
   The existing Windows installation is `localhost:5433`, `study_tracker_db`.
3. Review and apply the committed `HashRefreshTokens` migration with
   `dotnet ef database update -- --environment Development`.
4. Restart the API and verify login, refresh, revoke and course/session totals.

The migration renames Token to TokenHash, hashes every existing token using
PostgreSQL's built-in SHA-256, narrows the column and renames its unique index.
It does not require pgcrypto, replace users, change course/session data or edit
connection settings. Existing raw cookies remain valid after the upgrade.
Old API binaries must not run while/after the column rename is applied.
The previous migrations are unchanged.

A downgrade cannot recover raw tokens. It preserves the rows and revokes existing
sessions before restoring the old schema; users must log in again. Re-upgrading
keeps those rows revoked. A normal upgrade does not revoke active sessions.

## Concurrency

Refresh obtains a PostgreSQL row lock in an explicit transaction before checking
the token. The first valid request consumes it and inserts one hashed successor;
the second waits and then rejects the consumed token. Logout uses a conditional
atomic update. Password verification and access-token behavior remain unchanged.
A consumed token is rejected without revoking its whole token family. Frontends
still coordinate refresh requests, because a losing 401 clears its refresh cookie.

`MigrationTests` verifies legacy-cookie upgrade and downgrade; `AuthServiceTests` verifies
raw-value exclusion, expiry, logout and a race where two independent connections are confirmed waiting
on the same token row before it is released. No application database is used.
