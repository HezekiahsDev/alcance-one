# ADR 0008 — Browser Session and API Contract

## Status

Accepted

## Context

Phase 1 slice 1 connects the first real client, the Angular admin PWA, to the API. Two things had to be settled before any screens could be built:

1. **Where the browser keeps the staff refresh token.** Phase 0 returned it in the JSON body of login and refresh (ADR 0003, ADR 0004), so the client would have had to store it somewhere script can read it.
2. **How the API contract reaches the client.** ADR 0007 calls for a generated Angular client and a CI check against drift. The details of the generator and the document still needed deciding.

## Decision

### 1. The refresh token lives only in an HttpOnly cookie

- Login and refresh set the refresh token as a cookie named `alcance_one_refresh`, with these attributes:
  - `HttpOnly`: page script, including an XSS payload, can never read it.
  - `Secure`: browsers still accept it on `http://localhost` during development.
  - `SameSite=Strict`: never sent on cross-site requests, which blocks cross-site request forgery against refresh and logout.
  - `Path=/api/auth`: only the auth endpoints ever receive it.
  - It expires with the token (7 days, rotating, per ADR 0004).
- Response bodies never contain the refresh token. Login returns `{ token: { accessToken, expiresAtUtc }, user }`, and refresh returns `{ accessToken, expiresAtUtc }`.
- Refresh and logout read the cookie. A failed refresh and a logout both clear it.
- **The access token stays in memory only.** After a reload, the app resumes the session by calling refresh, which works from the cookie alone.
- **One refresh at a time.** Rotation treats a second, parallel use of a refresh token as theft and revokes the session (ADR 0004). So the client sends at most one refresh at a time, and requests that hit a 401 wait for that one refresh, then retry once.
- **Same-site deployment is required.** The SPA and the API must share a site: in development the Angular dev server proxies `/api` to the API, and in production `AlcanceOne.Web` serves the SPA. Cross-origin hosting would need CORS with credentials and a different cookie policy; that change requires a new ADR.

Alternatives rejected:
- `localStorage`: any XSS bug could read the token and keep a session alive for 7 days.
- Memory only: every reload would force a new login, which is poor for a POS that is reopened all day.

### 2. The API contract: committed OpenAPI 3.0 and a generated client

- `AlcanceOne.Web` writes its OpenAPI document at build time to `client/pos-admin/openapi/alcance-one.json`, and that file is committed.
  - It is OpenAPI 3.0 rather than 3.1, because client generators support 3.0 more reliably.
- Every endpoint returns typed results and declares its 401 and 403 responses, so every response has a schema.
- **Enums cross the wire as their names** (`"Tenant"`, not `1`), set globally on the API. The generated client therefore gets string union types.
- **The client generator is `ng-openapi-gen` 1.1.** It was evaluated against Angular 22 in this slice and works with it. It calls through Angular's `HttpClient`, so interceptors apply to every request. Its output goes to `src/app/core/api/generated`, is formatted with Prettier, and is committed.
- **Two CI checks:**
  - The .NET job fails if the build changes the committed document.
  - The Angular job regenerates the client and fails on any difference.

### 3. The document generator must never touch a database

The build-time generator runs `Program.cs`, including the code after `builder.Build()`.
- `Program.cs` detects the generator (entry assembly `GetDocument.Insider`), gives it a placeholder signing key, and skips database initialisation.
- Without this guard, every build would migrate and seed whatever database `ConnectionStrings:Default` pointed at. This happened once, during this slice: it added one permission row to a local dev database.

## Consequences

### Positive

- An XSS bug cannot steal a long-lived session token.
- The client cannot drift from the API without CI failing.
- String enums make the contract readable and the generated types precise.

### Negative

- The SPA and the API must be served from the same site, and cross-origin hosting needs a new decision.
- Non-browser clients (scripts, a future mobile app) must handle cookies to refresh, or will need a separate token flow.
- Changing an endpoint now means committing the regenerated document and the regenerated client in the same change.

## Revisit when

- The SPA must be hosted on a different site from the API.
- A native or mobile client needs to refresh staff tokens.
- The generator stops supporting a future Angular major version.
