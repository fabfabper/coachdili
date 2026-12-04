# Authentication & Authorization

Decision: [ADR-0004](adr/0004-cookie-auth-same-origin.md) — ASP.NET Core Identity with **cookie authentication**, SPA on the **same origin**.

## 1. Identity setup

- `ApplicationUser : IdentityUser<Guid>` and `ApplicationRole : IdentityRole<Guid>` live in **Infrastructure** (`Identity/`). The Domain never references them.
- `AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>`; Identity tables live in schema `identity`, domain tables in schema `app`.
- The link between a domain `Client` and a login is `Client.UserId` (Guid). There is **no** `Trainer` aggregate; the trainer is a user in role `Trainer`.
- Application code accesses users only via `IIdentityService` (create user, add to role, generate invitation/reset tokens, change email, lock/unlock) and the current user via `ICurrentUser` (`UserId`, `IsTrainer`, `ClientId?`).
- `ICurrentUser.ClientId` is read from the `coachdili:client_id` claim (`CoachDiliClaimTypes.ClientId`) of the auth cookie; it is only present for users in role `Client`. Role names live in `Roles` (Application), policy names in `Policies` (Api).

Identity options:
```csharp
options.User.RequireUniqueEmail = true;
options.SignIn.RequireConfirmedEmail = true;
options.Password.RequiredLength = 10;          // no other complexity rules (NIST 800-63B)
options.Password.RequireNonAlphanumeric = false;
options.Password.RequireUppercase = false;
options.Password.RequireDigit = false;
options.Lockout.MaxFailedAccessAttempts = 5;
options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
```

## 2. Cookie configuration

```csharp
services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "__Host-coachdili";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
    // API must return status codes, never redirect to a login page
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});
```

- Data Protection keys are persisted to PostgreSQL (`PersistKeysToDbContext`) so cookies survive restarts/redeploys.
- Security stamp validation interval: 5 minutes (so archiving a client / password change logs them out quickly).

## 3. CSRF protection

Cookie auth requires CSRF protection for state-changing requests:
1. `SameSite=Strict` cookie (primary defence).
2. ASP.NET Core **antiforgery** with the cookie-to-header pattern: the API sets a readable `XSRF-TOKEN` cookie (`GET /api/auth/antiforgery`, also refreshed after login); the frontend sends it as header `X-XSRF-TOKEN` on every `POST/PUT/PATCH/DELETE`. All mutating `/api` endpoints validate it (endpoint filter applied to the `/api` group). **Exception:** `/api/webhooks/*` is called server-to-server by Stripe, carries no cookie, and is authenticated by verifying the `Stripe-Signature` header instead (see [payments.md](payments.md) §4).
   - Antiforgery tokens are bound to the signed-in identity, so login and logout re-issue `XSRF-TOKEN` in their response; the SPA always reads the current cookie value.
   - Implementation: `MapEndpointGroups()` adds the filter automatically to every endpoint whose route starts with `/api` (except `/api/webhooks`). Endpoint groups do nothing extra.

## 4. Auth endpoints (custom, not `MapIdentityApi`)

`MapIdentityApi` is **not** used because self-registration must be impossible (clients are invited by the trainer).

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/auth/antiforgery` | anonymous | 204; issues the readable `XSRF-TOKEN` cookie |
| POST | `/api/auth/login` | anonymous | `{ email, password, rememberMe }` → 204, sets the auth cookie (persistent only with `rememberMe`) and a fresh `XSRF-TOKEN`; 401 `Auth.InvalidCredentials` for unknown email, wrong password or unconfirmed email; 423 `Auth.LockedOut` |
| POST | `/api/auth/logout` | authenticated | 204; clears the auth cookie and issues an anonymous `XSRF-TOKEN` |
| GET | `/api/auth/me` | authenticated | `{ userId, email, roles, clientId?, displayName, language? }` — clients: `displayName` = first + last name, `language` = preferred language; trainer: `displayName` = email, `language` = `null` |
| POST | `/api/auth/invitations/accept` | anonymous | `{ userId, token, password }` → 204; confirms email, sets the password, signs in (session cookie) and issues a fresh `XSRF-TOKEN`. 400 with `errors.token: Auth.InvalidToken` (also unknown user, already accepted, archived client or superseded link) or `errors.password: Auth.PasswordTooShort` |
| POST | `/api/auth/password/forgot` | anonymous | `{ email, language? }` → always 202 (no user enumeration). Only confirmed accounts get an email (in `language`, `de`/`en`, default `de`) with the link `/reset-password?email=…&token=…&lang=…` |
| POST | `/api/auth/password/reset` | anonymous | `{ email, token, newPassword }` → 204; signs out all sessions and lifts a lockout. 400 with `errors.token: Auth.InvalidToken` (also for an unknown email) or `errors.newPassword: Auth.PasswordTooShort` |
| POST | `/api/auth/password/change` | authenticated | `{ currentPassword, newPassword }` → 204; other sessions are signed out (security stamp), this one gets a refreshed cookie. 400 with `errors.currentPassword: Auth.CurrentPasswordIncorrect` or `errors.newPassword: Auth.PasswordTooShort` |

- Implementation: endpoints in `Api/Endpoints/AuthEndpoints.cs` call Application use cases in `Application/Auth/`, which use the ports `ISignInService` (cookie sign-in/out) and `IIdentityService`. Failed attempts count towards lockout even though the command fails (Identity saves them itself).
- Rate limiting (ASP.NET Core `RateLimiter`, fixed window per IP) on `login`, `forgot`, `reset`, `invitations/accept`: apply `.RequireRateLimiting(RateLimitPolicies.Auth)`. Limits are security configuration in appsettings (`RateLimiting:AuthPermitLimit`, default 10; `RateLimiting:AuthWindowSeconds`, default 60), not practice settings. Behind a reverse proxy, forwarded headers must be configured so the client IP is used (M5-5).
- Tokens in links (reset, invitation) are Base64Url-encoded by `IIdentityService` and passed back unchanged. Links are built from configuration `App:BaseUrl` (the SPA's public URL).
- Invitation flow: trainer creates client → trainer clicks "invite" (`POST /api/trainer/clients/{id}/invite`) → `IIdentityService` creates an unconfirmed user without password in role `Client` with the `coachdili:client_id` claim, generates an email-confirmation token → outbox email (in the client's preferred language) with link `/invitation?userId=…&token=…&lang=de` (token Base64Url-encoded). Re-inviting invalidates older tokens (update security stamp) and moves the login to the client's current email. Invitation tokens use their own token provider (`InvitationTokenProvider`) and are valid for **7 days**; password reset tokens keep the Identity default of 1 day.
- Archived clients: the login is blocked with a permanent lockout (`LockoutEnd = DateTimeOffset.MaxValue`) and the security stamp is updated. Login then fails with the generic `Auth.InvalidCredentials` (not `Auth.LockedOut`), and a password reset does not lift the block. Reactivating the client lifts it.
- 2FA: not in MVP; Identity supports adding TOTP later for the trainer account.

## 5. Trainer seeding

On startup (Development **and** Production) an idempotent seeder ensures roles `Trainer` and `Client` exist and that a trainer user exists, using configuration `Seed:TrainerEmail` / `Seed:TrainerPassword` (secret). If the trainer user exists, nothing is changed.

- Implementation: `IdentitySeeder` (Infrastructure `Persistence/Seeding`), called via `app.Services.SeedDatabaseAsync()` in `Program.cs` after migrations.
- The trainer is created with a confirmed email. If `Seed:TrainerEmail` or `Seed:TrainerPassword` is missing, only the roles are seeded and a warning is logged. A password that violates the Identity rules (e.g. shorter than 10 characters) fails startup.
- Local development: `appsettings.Development.json` sets `Seed:TrainerEmail` to `trainer@coachdili.local`; set the password once with `dotnet user-secrets set "Seed:TrainerPassword" "<at least 10 chars>" --project src/CoachDili.Api`. The compose `app` profile reads it from `SEED_TRAINER_PASSWORD` in `.env`.

## 6. Authorization

Two levels — **both** are required:

1. **Endpoint level** (Api): every endpoint group declares a policy. There is a fallback policy requiring an authenticated user, so forgetting it fails closed.
   - `Policies.Trainer` → role `Trainer`
   - `Policies.Client` → role `Client`
   - `Policies.Authenticated` → any signed-in user
   - Anonymous endpoints must call `.AllowAnonymous()` explicitly.
2. **Resource level** (Application handlers): handlers that serve both roles must check ownership via `ICurrentUser`, e.g. a client may read appointment X only if `appointment.ClientId == currentUser.ClientId`. Return `NotFound` (not `Forbidden`) for resources of other clients, to avoid leaking existence.

Route convention to keep this simple:
- `/api/trainer/...` — trainer-only endpoints (full data incl. `TrainerNotes`)
- `/api/me/...` — client self-service endpoints, always scoped to `ICurrentUser.ClientId`
- `/api/auth/...` — authentication
- `/api/webhooks/...` — external callbacks, `.AllowAnonymous()` + signature verification

Cookie note for Stripe Checkout: the return from `checkout.stripe.com` to our `success_url` is a cross-site top-level navigation, so a `SameSite=Strict` cookie is **not** sent on that first request. That is fine: the SPA's `index.html` is public, and the follow-up `fetch` calls are same-site and include the cookie. Do not relax `SameSite` because of this.

## 7. Frontend handling
- On app start call `GET /api/auth/me`; 401 → unauthenticated state.
- Any 401 response → clear query cache, redirect to `/login?returnUrl=…`.
- Route guards by role (`RequireRole`) are **UX only**; the server is the authority.
- Never store tokens or user data in `localStorage` (except non-sensitive UI preferences such as language).
