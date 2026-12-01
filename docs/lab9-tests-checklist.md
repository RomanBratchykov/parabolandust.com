# Lab 9 Test Status & Checklist for Test Models

Updated: 2026-12-01. Branch: `lab9`.

## 1. Current `dotnet test Platform.slnx --no-build -m:1` Result

**Result: 161 Passed, 15 Failed, 25 Skipped (Total: 201).**

| Test Project | Passed | Failed | Skipped | Notes |
|---|---:|---:|---:|---|
| `Platform.Messaging.Tests` | 60 | 0 | 0 | All green |
| `Accounts.Tests` | 39 | 0 | 3 | 3 Postgres integration tests skipped (no live DB) |
| `Newsletters.Tests` | 36 | 0 | 19 | 19 Postgres/API tests skipped (no live DB; API tests will also need auth headers once DB is enabled) |
| `GameStats.Tests` | 13 | 0 | 3 | 3 Mongo replica-set tests skipped (no live Mongo) |
| `Platform.Aggregator.Tests` | 13 | 15 | 0 | **15 failures** — pre-Lab-9 gRPC resilience fixtures lack an authenticated `HttpContext` |

### Exact cause of the 15 `Platform.Aggregator.Tests` failures
- Files: `Platform.Aggregator.Tests/GrpcRetryTests.cs` (12), `GrpcTimeoutTests.cs` (2), `GrpcTransportResilienceTests.cs` (1).
- Cause: `GrpcClientRegistration` attaches `IncomingBearerCredentials` via `AddCallCredentials`. Those tests invoke gRPC clients without an `HttpContext` or `Authorization: Bearer` token, so gRPC fails before sending with `StatusCode.Internal` (`InvalidOperationException: A validated incoming request is required for a business RPC.`).
- Fix for test model:
  - [ ] Seed `IHttpContextAccessor` with an authenticated `HttpContext` (`PlatformAuthentication.Scheme` + valid `Authorization: Bearer <test-jwt>` header) and `Authentication:Provider = IdentityJwt` in the test host setup for `GrpcRetryTests`, `GrpcTimeoutTests`, and `GrpcTransportResilienceTests`.
  - [ ] Re-run `dotnet test Platform.Aggregator.Tests/Platform.Aggregator.Tests.csproj -m:1` and confirm **28/28 passed**.

---

## 2. Automated Test Checklist (Assign to Test Models)

### A. Auth & Token Unit/Integration Tests (`Services/Auth/Auth.Api`)
- [ ] `JwtTokenService`: 15-minute access expiry, `sub`, `unique_name`, `role`, `email`, `email_verified` claims; rejects unconfirmed email, wrong signing key, wrong issuer, wrong audience, expired token.
- [ ] Refresh token lifecycle: 7-day expiry, hashed storage, atomic rotation revokes old token and links replacement, replay fails with 401, concurrent refresh requests with one cookie produce at most 1 successor.
- [ ] Lockout & password policy: password < 8 rejected; 5 failed logins trigger lockout; valid password rejected while locked out.
- [ ] Email confirmation & password reset: one-use expiring tokens; reset revokes all active refresh tokens for that user; non-admin cannot self-assign `Admin` via register/profile/roles.

### B. Shared Authorization & Permission Handler (`Platform.ServiceDefaults/Authorization`)
- [ ] `PermissionAuthorizationHandler`:
  - [ ] Grants exact `(rsname, scope)` match (e.g., `orders-api` + `orders:update`).
  - [ ] Denies (403, never 500) on missing `authorization` claim, malformed JSON, null/wrong types, oversized claim (> 65536 chars), wrong `rsname`, substring scope (e.g., `orders:read2`), or role-only token without `authorization.permissions`.
- [ ] `PlatformAuthorization`:
  - [ ] `IdentityServer` mode splits space-delimited `scope` claims and denies missing read/write scope with 403.
  - [ ] `IdentityJwt` mode restricts `AdminOnly` and write/approve/publish/payments policies to `Admin` role.
  - [ ] Active provider never accepts tokens from an inactive provider.

### C. Owner-Before-Cache & M2M Isolation
- [ ] `Accounts.Api`: User A gets 403 on User B's `/api/users/{B}`, `/api/donations/{B}`, and `AccountsGrpcService.GetUser(B)`; `POST /api/users` returns 403 for non-Admin.
- [ ] `Newsletters.Api`: User A gets 403 on User B's `/api/subscriptions/{B}`, `POST /api/subscriptions` with `userId = B`, and `/api/users-copy/{B}/subscriptions` (including after warming Redis cache as Admin).
- [ ] `GameStats.WebApi` & `Platform.Aggregator`: User A gets 403 on User B's `/api/stats/users/{B}` and `/api/aggregator/users/{B}/dashboard` (including warm cache).
- [ ] M2M `client_credentials` token (no `sub`, has `client_id`) is allowed on downstream gRPC read methods (`GetUser`, `GetUserSubscriptions`, `GetStatistics`) and denied (403) on human dashboard/owner endpoints.
- [ ] Gateway strips spoofed `X-User-Id` header before proxying.

---

## 3. Live Runtime Checklist (Docker + PostgreSQL + Pulumi + Postman)

Execute in a live environment and record actual HTTP statuses + redacted evidence in `docs/lab9-verification.md`:
- [ ] Re-run the 25 skipped Postgres/Mongo integration tests with live databases (`Accounts.Tests`, `Newsletters.Tests`, `GameStats.Tests`); update `NewsletterApiTests` with valid test auth headers.
- [ ] **IdentityJwt mode:** run all 18 Auth routes in `docs/lab9/postman-collection.json` via `https://localhost:5001`.
- [ ] **IdentityServer mode:** run Postman Authorization Code, Swagger Code + PKCE (`https://localhost:5001/swagger`), and Aggregator M2M Client Credentials.
- [ ] **Keycloak + Pulumi mode:** run `pulumi preview` → `pulumi up` → `pulumi stack output` → second `pulumi preview`; complete all **52 matrix cells** (`admin`, `manager`, `user`, `guest` × 13 endpoints) and offline JWKS check.
