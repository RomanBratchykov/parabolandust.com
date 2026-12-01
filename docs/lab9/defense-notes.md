# Lab 9 Defense Notes (15 Control Questions)

1. **Why short-lived access tokens (15 min) + long-lived refresh tokens (7 days)?**
   Access JWTs are stateless and cannot be revoked instantly without a central lookup; keeping them at 15 minutes bounds exposure if leaked. Refresh tokens are stored in the database so sessions can be revoked, rotated, and invalidated on password reset or logout.
2. **Why transmit refresh tokens in `HttpOnly` cookies instead of JSON/localStorage?**
   `HttpOnly` prevents JavaScript (XSS) from reading the refresh token, while `Secure` and `SameSite` plus antiforgery checks reduce transport leakage and cross-site refresh abuse.
3. **How does refresh token rotation protect against theft?**
   Each `/auth/refresh-token` call atomically revokes the presented token and links it to a single replacement. Replaying an already-rotated token fails (and concurrent requests produce at most one successor).
4. **Authentication vs Authorization?**
   Authentication proves *who* the caller is (signature, issuer, audience, expiry → `401 Unauthorized`). Authorization decides *what* that caller may do (roles, ownership, scopes, permissions → `403 Forbidden`).
5. **Authorization Code Flow vs Client Credentials Flow?**
   Authorization Code involves a human user logging in via browser redirect (yielding a `sub` claim). Client Credentials authenticates a service (Aggregator) directly with `client_id`/`client_secret` and has no human `sub`.
6. **Why is PKCE mandatory for public clients like Swagger UI or SPAs?**
   Public clients cannot hold a secret safely. PKCE binds the authorization code to a per-flow `code_verifier` / SHA-256 `code_challenge`, preventing intercepted authorization codes from being exchanged by an attacker.
7. **Roles vs Permissions (RBAC vs fine-grained permission policies)?**
   Roles group users (`admin`, `manager`, `user`, `guest`), while permissions express exact resource actions (`orders:update`, `orders:delete`). Endpoints check permissions, so changing what a `manager` may do happens in IdP policy without redeploying services.
8. **Why does every microservice validate JWTs and permissions locally?**
   Defense in depth: even if the Gateway is bypassed on an internal network, each service independently verifies signature, issuer, audience, ownership, and `[RequirePermission]` without calling the IdP on every request.
9. **How do offline JWT permissions work when Keycloak is temporarily unreachable?**
   Once OIDC discovery/JWKS keys are cached, each API verifies the JWT signature and parses `authorization.permissions` locally in `PermissionAuthorizationHandler` until token expiration — zero per-request calls to Keycloak.
10. **What does OpenID Connect add on top of OAuth 2.0?**
    OAuth 2.0 delegates API authorization (`access_token`); OIDC adds an identity layer (`openid` scope, `id_token`, discovery `/.well-known/openid-configuration`, JWKS, and standard user claims).
11. **Why provision Keycloak with Pulumi (IaC) instead of clicking in the Admin Console?**
    Declarative C# code in `infra/keycloak/` is version-controlled, peer-reviewed, repeatable across environments, and converges idempotently via `pulumi preview` / `pulumi up`.
12. **What is the API Gateway's role in authentication?**
    Gateway is the single external entry point: it routes `/auth/**` and `/users/**` to Auth, validates bearer tokens before proxying protected routes, strips spoofed `X-User-Id` headers, and forwards `Authorization` and `Set-Cookie`.
13. **Why can `manager` call `PUT /orders/{id}` (200) but get `403` on `DELETE /orders/{id}`?**
    In Keycloak's `orders-api` resource server, `orders:update` has a role policy including `admin` and `manager`, while `orders:delete` only permits `admin`. `DonationsController` enforces `[RequirePermission("orders:update")]` vs `[RequirePermission("orders:delete")]`.
14. **Resource Server vs OAuth Client in Keycloak / Duende?**
    A Client requests tokens (`postman`, `swagger`, `aggregator-service`). A Resource Server (`orders-api`, `products-api`, `payments-api`) defines the protected API audience, resources, scopes, and authorization policies.
15. **How are Auth/IdP string subjects safely mapped to numeric Accounts IDs?**
    `Accounts.Api` stores an explicit `(issuer, subject) -> user_id` link table (`identity_links`) and exposes `/internal/identity/self`. Business services resolve ownership server-side before touching caches or data — never casting `sub` to `long` or trusting client headers.
