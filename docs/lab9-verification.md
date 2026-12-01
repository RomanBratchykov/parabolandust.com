# Lab 9 Runtime Verification Checklist (Pending Execution)

Updated: 2026-12-01. Branch: `lab9`.

> Build status: `dotnet build Platform.slnx --no-restore -m:1` and `dotnet build infra/keycloak/KeycloakInfra.csproj --no-restore -m:1` **passed with 0 errors**.
> Runtime checks below are **pending** execution in an environment with Docker Desktop, PostgreSQL, Pulumi CLI, and Postman/browser access. Assign another model or run manually and record actual HTTP statuses + redacted evidence under `docs/lab9/`.

## Provider & Domain Mapping Summary

- **Security databases:** PostgreSQL (`IdentityDb` -> `identity_db`, `IdentityServerDb` -> `identityserver_db`), separate from business databases (`accounts_db_p1`, `accounts_db_p2`, `game_stats_db`).
- **Active provider switch:** `Authentication:Provider = IdentityJwt | IdentityServer | Keycloak` (one active issuer per run).
- **Canonical 13-endpoint matrix routes (via Gateway `http://localhost:5000` / `https://localhost:5001`):**
  - `orders-api` -> `Accounts.Api` (`DonationsController` mapped on `/orders` and `/api/donations`): `GET /orders`, `POST /orders`, `PUT /orders/{id}`, `DELETE /orders/{id}`, `POST /orders/{id}/approve`.
  - `products-api` -> `Newsletters.Api` (`NewslettersController` mapped on `/products` and `/api/newsletters`): `GET /products`, `POST /products`, `PUT /products/{id}`, `DELETE /products/{id}`, `POST /products/{id}/publish`.
  - `payments-api` -> `Payments.Api` (`PaymentsController` mapped on `/payments`): `GET /payments`, `POST /payments/process`, `POST /payments/refund`.

## Checklist for Runtime Test Models

### V1–V4: IdentityJwt Mode (`Authentication:Provider=IdentityJwt`)
- [ ] Launch AppHost with PostgreSQL + Auth + Gateway + Business APIs; verify `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `RefreshTokens` tables exist in `identity_db`.
- [ ] Apply `db/p1/migrations/20261125_identity_links.sql` to `accounts_db_p1` if reusing an existing volume.
- [ ] Exercise all 18 routes in `docs/lab9/postman-collection.json` folder 1 through `https://localhost:5001`.
- [ ] Verify: password < 8 rejected; 5 failed logins lock out account; unconfirmed email cannot log in; confirmation/reset tokens are one-use; reset revokes all refresh tokens.
- [ ] Verify refresh cookie is `HttpOnly`, `Secure`, 7-day expiry; access JWT is 15-minute expiry with `sub`, `unique_name`, `role`, `email`, `email_verified`.
- [ ] Verify concurrent refresh with one cookie succeeds at most once; replay returns 401.
- [ ] Verify owner isolation: User A calling `/api/users/{B}`, `/api/donations/{B}`, `/api/users-copy/{B}/subscriptions`, `/api/stats/users/{B}`, `/api/aggregator/users/{B}/dashboard` (including after warming cache as Admin) returns `403`. Spoofed `X-User-Id` is stripped by Gateway and ignored by backends.

### V5–V7: IdentityServer Mode (`Authentication:Provider=IdentityServer`)
- [ ] Launch AppHost with `Authentication:Provider=IdentityServer`, `Authentication:Authority=https://localhost:5002`.
- [ ] Verify all 3 EF contexts migrated in `identityserver_db` (`AspNetUsers`, `Clients`, `ApiResources`, `ApiScopes`, `PersistedGrants`).
- [ ] Complete Postman Authorization Code flow (`https://oauth.pstmn.io/v1/callback`) and Swagger Code + PKCE (`https://localhost:5001/swagger/oauth2-redirect.html`). Verify missing PKCE verifier is rejected.
- [ ] Verify Aggregator M2M Client Credentials token (`aggregator_service`, scopes `orders.read products.read`) has no `sub` claim and succeeds on downstream gRPC reads.
- [ ] Verify token missing `orders.write` / `products.write` gets `403` on write endpoints; IdentityJwt tokens are rejected with `401`.

### V8–V10: Keycloak + Pulumi Mode (`Authentication:Provider=Keycloak`)
- [ ] Launch AppHost with `Authentication:Provider=Keycloak`, `Authentication:Authority=http://localhost:8080/realms/DevRealmDrivers`, `Authentication:RequireHttpsMetadata=false`.
- [ ] From `infra/keycloak/`, configure secrets and run `pulumi preview` -> `pulumi up` -> `pulumi stack output` -> second `pulumi preview` (converged).
- [ ] Complete temporary password change for `lab9.admin`, `lab9.manager`, `lab9.user`, `lab9.guest`.
- [ ] Acquire RPT tokens via UMA exchange (`grant_type=urn:ietf:params:oauth:grant-type:uma-ticket`) for `orders-api`, `products-api`, `payments-api` and record all 52 cells (13 endpoints x 4 roles) below.
- [ ] Verify `manager` gets `200` on `PUT /orders/{id}` and `403` on `DELETE /orders/{id}`; `manager`, `user`, `guest` get `403` on all 3 `/payments` endpoints; missing token gets `401` on all 13 endpoints.
- [ ] Verify offline validation: stop external Keycloak reachability after JWKS cache warms; existing valid JWTs continue authorizing locally.

## 52-Cell Matrix Results Table (Fill During Live Run)

| Endpoint | Permission | admin | manager | user | guest |
|---|---|---|---|---|---|
| `GET /orders` | `orders:read` | _pending_ | _pending_ | _pending_ | _pending_ |
| `POST /orders` | `orders:create` | _pending_ | _pending_ | _pending_ | _pending_ |
| `PUT /orders/{id}` | `orders:update` | _pending_ | _pending_ | _pending_ | _pending_ |
| `DELETE /orders/{id}` | `orders:delete` | _pending_ | _pending_ | _pending_ | _pending_ |
| `POST /orders/{id}/approve` | `orders:approve` | _pending_ | _pending_ | _pending_ | _pending_ |
| `GET /products` | `products:read` | _pending_ | _pending_ | _pending_ | _pending_ |
| `POST /products` | `products:create` | _pending_ | _pending_ | _pending_ | _pending_ |
| `PUT /products/{id}` | `products:update` | _pending_ | _pending_ | _pending_ | _pending_ |
| `DELETE /products/{id}` | `products:delete` | _pending_ | _pending_ | _pending_ | _pending_ |
| `POST /products/{id}/publish` | `products:publish` | _pending_ | _pending_ | _pending_ | _pending_ |
| `GET /payments` | `payments:read` | _pending_ | _pending_ | _pending_ | _pending_ |
| `POST /payments/process` | `payments:process` | _pending_ | _pending_ | _pending_ | _pending_ |
| `POST /payments/refund` | `payments:refund` | _pending_ | _pending_ | _pending_ | _pending_ |
