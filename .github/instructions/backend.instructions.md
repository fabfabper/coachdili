---
applyTo: "backend/**"
---
# Backend instructions

Follow [docs/architecture.md](../../docs/architecture.md) and [docs/backend.md](../../docs/backend.md). Key rules:

- Respect the dependency rule: Domain (no dependencies) ← Application ← Infrastructure/Api. Api never uses `AppDbContext` directly.
- One use case per folder in Application: `XxxCommand`/`XxxQuery`, `…Handler` (`internal sealed`), `…Validator`, DTOs.
- Return `Result`/`Result<T>` with `Error` codes (`"Noun.Reason"`); do not throw for expected failures.
- Domain entities: private setters, factory methods, behaviour methods enforcing invariants; pass `now` in; use `TimeProvider` elsewhere.
- Queries: `AsNoTracking()` + `Select` projection; paged/bounded lists.
- Do not call `SaveChangesAsync` in handlers (TransactionDecorator does it).
- Endpoints: Minimal API groups implementing `IEndpointGroup`, typed results, `.WithName()`, `.WithTags()`, explicit `.RequireAuthorization(...)` or `.AllowAnonymous()`. Routes per [docs/api.md](../../docs/api.md).
- `/api/me/*` handlers must scope every query to `ICurrentUser.ClientId`; other clients' resources → 404.
- Package versions only in `Directory.Packages.props`. Forbidden: MediatR, AutoMapper, FluentAssertions.
- Never log PII (names, emails, phone, trainer notes).
- Business thresholds (deadlines, limits, buffers, currency, time zone) come from `ISettingsProvider` (DB, trainer-editable) and are passed into domain methods. Never use constants or `IOptions` for them. Secrets and infrastructure config stay in appsettings/env/user-secrets, never in the DB. See [docs/settings.md](../../docs/settings.md).
- Stripe only via `IPaymentGateway` (Stripe.net in Infrastructure only). Orders are fulfilled **only** by verified, idempotently processed webhooks. Amounts come from the order snapshot. See [docs/payments.md](../../docs/payments.md).
- Model change ⇒ new EF migration in `Infrastructure/Persistence/Migrations`.
- Tests: domain rules → `Domain.Tests`; endpoints → `Api.IntegrationTests` (happy, 400, 401, 403, foreign-resource 404).
