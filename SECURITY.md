# Security – OWASP Top 10 audit

A short audit of CampusMarket against the OWASP Top 10 (2021): what is already in place, what the
security headers / forwarded headers change adds, and what is known to be missing.
Paths are relative to `src/CampusMarket.Api/` unless they start at the repository root.

## Already in place

| OWASP | Control | Where |
|---|---|---|
| A01 Broken Access Control | The member list (`GET /api/v1/members`) is authenticated (any logged-in member, `RequireAuthorization()` on `GetMembersEndpoint`); emails are left out of the response for everyone but an Admin, who is also the only role that can search by email. `GET /api/v1/members/{id}` returns the `email` only to the member themself or an Admin. Hidden listings answer 404 to everyone but their seller and Admins (PR #202, `fix/owasp-data-exposure`) | `Features/Members/GetMembers/GetMembersEndpoint.cs`, `Features/Members/GetMembers/GetMembersHandler.cs`, `Features/Members/GetMemberById/`, `Domain/Listings/Listing.cs`, `Features/Listings/GetSimilarListings/` |
| A01 | Admin role policy on the admin endpoints | `CampusMarketSetup.cs` (`AddPolicy("Admin", ...)`), `Features/Admin/` |
| A01 | CORS limited to the origins in `Cors:AllowedOrigins`, no credentials | `CampusMarketSetup.cs` (`FrontendCorsPolicy`) |
| A02 Cryptographic Failures | Passwords hashed with ASP.NET Core Identity `PasswordHasher` (PBKDF2) | `Infrastructure/Auth/AspNetPasswordHasher.cs` |
| A02 | Refresh tokens, password-reset tokens and 2FA codes are stored only as SHA-256 hashes | `Domain/Members/RefreshToken.cs`, `Domain/Members/PasswordResetToken.cs`, `Domain/Members/TwoFactorChallenge.cs` |
| A02 | Production refuses to start without a JWT key of the minimum length, without the PostgreSQL connection string, or with SMTP without TLS | `CampusMarketSetup.cs` (`ValidateCampusMarketProductionConfiguration`) |
| A03 Injection | No raw SQL: all data access goes through EF Core LINQ (no `FromSqlRaw` / `ExecuteSqlRaw` outside the generated migrations) | `Infrastructure/Persistence/` |
| A03 | The OG share page HTML-encodes every value that comes from a listing | `Features/Listings/GetListingShare/GetListingOgEndpoint.cs` |
| A04 Insecure Design | Refresh tokens are rotated on every use (the old one is revoked), revoked on logout, password change, password reset and suspension | `Features/Auth/Refresh/RefreshHandler.cs`, `Features/Auth/Logout/`, `Features/Auth/ChangePassword/ChangePasswordHandler.cs`, `Features/Auth/ResetPassword/ResetPasswordHandler.cs` |
| A04 | 2FA challenge: limited lifetime, at most 5 wrong codes (`MaxAttempts`), single use | `Domain/Members/TwoFactorChallenge.cs`, `Features/Auth/TwoFactor/` |
| A04 | Rate limiting per client IP: login, Google sign-in, forgot password and 2FA (5/min), register (5/min), search by photo (5/min, `RateLimiting:PhotoSearchPermitLimit`), translation (30/min) | `CampusMarketSetup.cs` (`AddRateLimiter`), the `*Endpoint.cs` files with `RequireRateLimiting` |
| A06 Vulnerable and Outdated Components | Automated dependency updates: Dependabot checks NuGet, npm and GitHub Actions weekly (minor and patch updates grouped in one PR per ecosystem; major updates are ignored by Dependabot and updated manually by the team) | `.github/dependabot.yml` (root) |
| A07 Identification and Authentication Failures | Short-lived JWT (15 min), suspension takes effect immediately on existing tokens | `appsettings.json` (`Jwt:ExpiresMinutes`), `Infrastructure/Auth/SuspensionJwtEvents.cs` |
| A07 | Per-account login lockout (on top of the per-IP limit): 5 wrong passwords within 15 minutes lock the account for 15 minutes; a locked account gets the same 401 `Auth.InvalidCredentials` as a wrong password (even with the right one, before any 2FA code), unknown emails are not tracked, a successful login or a password reset clears it, and the lock writes an `AccountLocked` audit entry. Limits in `Auth:Lockout`, validated at startup | `Domain/Members/Member.cs` (`RecordFailedLogin`, `IsLockedOut`, `ClearFailedLogins`), `Features/Auth/Login/LoginHandler.cs`, `Features/Auth/ResetPassword/ResetPasswordHandler.cs`, `Common/Auth/LockoutOptions.cs`, `CampusMarketSetup.cs` (`AddOptions<LockoutOptions>`), `appsettings.json` (`Auth:Lockout`), `Infrastructure/Persistence/Migrations/20261210143214_AddAccountLockout.cs` |
| A07 | Refresh-token reuse detection: presenting an already rotated token again revokes every active refresh token of the member (token theft response) and answers the usual 401 `Auth.InvalidRefreshToken`. A token revoked by logout, password change or reset, or suspension does not trigger it. Access tokens already issued still work until they expire (15 min) | `Features/Auth/Refresh/RefreshHandler.cs` |
| A02 / A03 | The refresh token is only in the cookie `campusmarket_refresh` (`HttpOnly`, `Secure` outside Development (always set there; only Development runs on plain http, so Sonar S2092 is suppressed with `NOSONAR` on those lines of `Options`), `SameSite=Strict`, `Path=/api/v1/auth`, 7 days), never in a JSON body, so a script of the page cannot read it. The access token is kept in memory only; `localStorage` holds just a "logged in" marker. An XSS could still make requests while the page is open, but it cannot take the session away with it | `Common/Http/RefreshTokenCookie.cs`, `Features/Auth/`, `frontend/src/api/tokens.ts` (root) |
| A01 | CSRF on refresh and logout (the only endpoints that act on a cookie): `SameSite=Strict`, and the cookie is read only with the header `X-CampusMarket-Auth`, which a form cannot send and another origin can send only after a CORS preflight that never allows credentials. Without it the answer is the usual 401 `Auth.InvalidRefreshToken` and nothing changes | `Common/Http/RefreshTokenCookie.cs`, `Features/Auth/Refresh/RefreshEndpoint.cs`, `Features/Auth/Logout/LogoutEndpoint.cs` |
| A08 Software and Data Integrity Failures | Stripe webhooks are verified with the signing secret; ML model artifacts are checked against their SHA-256; the search/photo models are downloaded and checked against a SHA-256 in the Docker build | `Infrastructure/Payments/StripeWebhookVerifier.cs`, `Domain/ModelVersions/ModelArtifact.cs`, `ml/scripts/download-search-model.sh` (root) |
| A09 Security Logging and Monitoring Failures | Audit log for admin, security and payment actions; correlation id in every log line; request metrics | `Domain/AuditLog/`, `Features/AuditLog/`, `Infrastructure/Logging/CorrelationIdMiddleware.cs`, `Infrastructure/Observability/` |
| A05 Security Misconfiguration | OpenAPI / Scalar only in Development; the container runs as a non-root user | `Program.cs`, `Dockerfile` (root) |

## Correlation id and logging

- `X-Correlation-Id` is validated (at most 64 characters; letters, digits, `-` and `_`); anything else is replaced by a new Guid, so a client cannot inject newlines, markup or very long values into the logs.
- The final id is returned in the `X-Correlation-Id` response header, is the `traceId` of every ProblemDetails body, and is in the logging scope of every log line.
- In Production the console logs are JSON (built-in JSON formatter, scopes included), which keeps one event per line. Request bodies, tokens and passwords are never logged.
- Code: `Infrastructure/Logging/CorrelationIdMiddleware.cs`, `Infrastructure/Logging/LoggingExtensions.cs`, `Infrastructure/ErrorHandling/ErrorHandlingExtensions.cs`.

## Added by this change

| OWASP | Control | Where |
|---|---|---|
| A05 | Security headers on every response: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin` | `Infrastructure/Security/SecurityHeadersMiddleware.cs`, `Program.cs` |
| A05 | `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` on the API paths (`/api`, `/health`, `/openapi`), including the OG share page, which has no script or style. The SPA is served by the API from the same origin, so its pages get `script-src 'self' 'sha256-…' https://accounts.google.com/gsi/client; object-src 'none'; base-uri 'self'; frame-ancestors 'none'`: our own scripts, the inline theme script of `frontend/index.html` (by hash, checked by a test) and Google sign-in. Stripe needs no entry (Checkout is a redirect, no Stripe.js). `/scalar` (Development) has its own inline script and gets no `script-src` | `Infrastructure/Security/SecurityHeadersMiddleware.cs` |
| A05 | An endpoint's own header wins: the middleware adds each of these headers only when the response does not have it yet, so `GET /api/v1/photos/{id}` keeps its own `Content-Security-Policy: default-src 'none'` (for the generated SVG images) and still gets the other headers | `Infrastructure/Security/SecurityHeadersMiddleware.cs` |
| A02 | `Strict-Transport-Security: max-age=31536000` in Production only (not in Development or the tests) | `Infrastructure/Security/SecurityHeadersMiddleware.cs` |
| A04 / A09 | Forwarded headers behind the Render proxy: `X-Forwarded-For` and `X-Forwarded-Proto`, only the last hop (`ForwardLimit = 1`), and only from a trusted network (loopback plus `ForwardedHeaders:KnownNetworks`). The rate limiter and the logs then see the real client IP; a client that sends its own `X-Forwarded-For` directly is ignored | `CampusMarketSetup.cs` (`ForwardedHeadersOptions`), `Program.cs` (`UseForwardedHeaders`) |

**Render setting.** Render's proxy appends the address it sees to `X-Forwarded-For` and does not clear
what the client sent, so only the last entry can be trusted (that is what `ForwardLimit = 1` takes).
Render does not publish the address range its proxy connects from, so it is not hard-coded: set
`ForwardedHeaders__KnownNetworks__0` on the Render service to the private range the proxy connects
from (check it once by logging `Connection.RemoteIpAddress` on Render, typically a `10.x.x.x` address,
so `10.0.0.0/8`). Until it is set, the forwarded headers are ignored and the API behaves as before
(all callers share the proxy's IP in the rate limiter).

## Known remaining items

| OWASP | Item | Where |
|---|---|---|
| A04 | Rotation is atomic (the old token is revoked by a conditional update in the same transaction as the insert of the new one, so of two concurrent refreshes with the same cookie only one wins; the other gets the 401 `Auth.InvalidRefreshToken`). A rotated token presented again less than 30 s after the rotation (`RefreshToken.ReuseGracePeriod`: lost response, two tabs, retry) gets the 401 without revoking the other sessions. After 30 s a reuse revokes every active token of the member as before, so a response lost for longer than that still ends every session and the member logs in again | `Features/Auth/Refresh/RefreshHandler.cs`, `Domain/Members/RefreshToken.cs`, `Infrastructure/Persistence/EfRefreshTokenRepository.cs`, `frontend/src/api/client.ts` (root) |
| A04 | The reuse check infers a rotation from matching timestamps (a token of the same member was created at the instant the presented token was revoked); there is no explicit "replaced by" link, because that needs a migration. A token revoked and replaced at the same instant by something other than a rotation would count as rotated | `Features/Auth/Refresh/RefreshHandler.cs`, `IRefreshTokenRepository.ExistsCreatedAtAsync` |
| A04 | The old JSON contract is gone: `refreshToken` is no longer in the body of login, verify-code or refresh answers, nor accepted in the body of refresh and logout. Any client other than this SPA (mobile app, script, Postman collection) must be updated to keep the cookie and send the `X-CampusMarket-Auth` header | `Features/Auth/`, `Common/Http/RefreshTokenCookie.cs` |
| A04 | Logout without the guard header answers 401 and leaves the cookie in the browser (it cannot be told from a forged request) | `Features/Auth/Logout/LogoutEndpoint.cs` |
| A05 | The SPA CSP restricts scripts only: no `default-src`, `style-src`, `img-src`, `connect-src` or `frame-src` (inline styles, Google sign-in, map tiles, Nominatim and `data:`/`blob:` previews would need a tested list) | `Infrastructure/Security/SecurityHeadersMiddleware.cs` |
| A05 | `ForwardedHeaders__KnownNetworks__0` must be set on Render (see above) | Render environment |
| A10 SSRF | Not applicable as far as audited: the server only calls fixed, configured hosts (DeepL, Stripe, Brevo, Cloudflare, GitHub) | `Infrastructure/` |
