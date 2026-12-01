# ADR 0004 — Phase 0 Auth Hardening

## Status

Accepted

## Context

A review of the Phase 0 foundation found three gaps in the security model that later phases would build on:

1. `/api/auth/login` had no brute-force protection (`lockoutOnFailure: false`, no rate limiting) and did not audit failed logins.
2. Refresh-token rotation read the token, checked it, then revoked it, with no atomic claim. Concurrent refreshes with one token could each receive a new token, defeating the reuse detection in ADR 0003.
3. Anonymous storefront visitors were resolved to `UserScope.Tenant`, the same scope as signed-in tenant staff, so tenant query filters exposed staff-only rows (audit logs, role permissions, stores) to any storefront code path.

## Decision

### 1. Login lockout, rate limiting, and failure auditing

- Identity lockout is enabled: 5 failed attempts lock the account for 15 minutes.
- Login and refresh share a per-client-IP fixed-window rate limit (`RateLimiting:Auth`, default 10 requests per 60 seconds), returning `429`.
- Wrong password, locked-out, and inactive accounts all return the same `401`, so responses do not reveal account state. Each is recorded as an `auth.login_failed` audit entry with a reason. Failures for unknown emails are logged without the submitted email.

### 2. Atomic refresh-token claim

Rotation claims the token with a conditional `UPDATE … WHERE "RevokedAtUtc" IS NULL` inside a transaction, then inserts the replacement. Exactly one concurrent request can win. A loser is treated as token reuse, per ADR 0003, and revokes the whole family.

### 3. Separate `Storefront` scope

`UserScope.Storefront` represents an anonymous storefront visitor. It is a request-context scope only: never assigned to users, roles, or audit entries, and never accepted from a token claim. All existing query filters match only `Tenant` or `Vendor`, so storefront requests see no rows by default. Storefront features must opt in per entity when they are built.

## Consequences

- A legitimate client that fires two refreshes in parallel (for example, two tabs) will be signed out, because the losing request revokes the family. Clients should serialize refreshes.
- Account lockout lets an attacker lock a known account deliberately. The per-IP rate limit bounds this; revisit if it becomes a support problem.
- The rate limiter partitions by `Connection.RemoteIpAddress`. Behind a reverse proxy, forwarded headers must be configured first or all clients share one limit.
- Storefront features in later phases need an explicit decision about which tenant data is public.
