# Testing strategy

Tests are part of every task (see Definition of Done in [AGENTS.md](../AGENTS.md)).

## 1. Backend

| Project | Scope | Tools | Notes |
|---|---|---|---|
| `CoachDili.Domain.Tests` | Aggregates, value objects, domain services (e.g. slot calculation, credit selection, status transitions) | xUnit v3, Shouldly | Pure, fast, no mocks needed. **Every business rule in [domain.md](domain.md) has at least one test.** |
| `CoachDili.Application.Tests` | Handlers & validators with non-trivial logic | xUnit v3, Shouldly, NSubstitute | Use NSubstitute for ports (`ICurrentUser`, `IIdentityService`, `IEmailSender`) and `FakeTimeProvider`. For DB access prefer integration tests over mocking `DbSet`. |
| `CoachDili.Api.IntegrationTests` | Endpoints end-to-end incl. auth, validation, persistence | `WebApplicationFactory`, Testcontainers.PostgreSql, Respawn | `ApiFactory` is an xUnit v3 **assembly fixture**: one PostgreSQL container and one migrated API host per test run. Test classes inject `ApiFactory` and derive from `IntegrationTestBase`, which resets data with Respawn before each test. `SignInAsTrainerAsync()` / `SignInAsClientAsync(clientId)` return a `TestUser` whose `HttpClient` sends the auth cookie and XSRF header. Tests in this assembly run serially (shared database). After each reset the practice settings row is re-seeded with its defaults and the settings cache is cleared. The shared host has a very high auth rate limit; rate-limit tests use `CreateFactoryWithAuthRateLimit(n)`. |
| `CoachDili.ArchitectureTests` | Layer dependency rules, naming conventions, handlers are `internal sealed`, domain has no EF/ASP.NET references | NetArchTest.eNhancedEdition | Must always pass. |

Conventions:
- Test naming: `Method_Scenario_ExpectedResult` (e.g. `Cancel_AfterDeadlineByClient_SetsLateCancelled`).
- Arrange/Act/Assert separated by blank lines; one behaviour per test; use `[Theory]` for rule tables.
- Test data via small builders/object mothers (`ClientBuilder`, `AppointmentBuilder`) in a shared `TestUtilities` folder per project.
- Time is always controlled via `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing).
- **Every endpoint** needs integration tests for: happy path, validation error (400), unauthenticated (401), wrong role (403), and — for `/api/me` endpoints — access to another client's resource (404).
- No sleeping/`Task.Delay` in tests.
- **Stripe:** never call Stripe in automated tests. Use `FakePaymentGateway` and signed fake webhook payloads (see [payments.md](payments.md) §9).
- **Settings:** tests set the settings they depend on explicitly (`PracticeSettingsBuilder` / seeding helper), so a changed default cannot silently change test outcomes.
- **Background jobs** (outbox, Stripe inbox, hold expiry) expose a "process once" method that tests call directly, instead of waiting for the hosted service. The test host removes `OutboxBackgroundService`; outbox tests create `OutboxProcessor` with a `FakeEmailTransport` and `FakeTimeProvider`. `SmtpEmailTransportTests` sends through a real Mailpit container.

## 2. Frontend

| Level | Tools | Scope |
|---|---|---|
| Unit | Vitest | pure functions (formatting, zod schemas, mappers) |
| Component | Vitest + Testing Library + MSW (`jsdom`) | pages and components through user interactions; MSW handlers for API |
| E2E | Playwright | critical journeys against real backend + DB (Docker): login, trainer creates client & invites, client accepts invitation, trainer sells package & records payment, client books & cancels appointment, client buys a package / books & pays (Stripe faked by the backend `E2E` environment, which auto-fulfils orders) |

Conventions:
- Query by role/label/text (`getByRole('button', { name: … })`), never by CSS class or test IDs unless unavoidable.
- `shared/i18n/locales.test.ts` fails when a translation key exists in only one language.
- Render helpers `renderWithProviders()` / `renderApp(url)` (in `src/test/`) provide QueryClient, Router, i18n (language `de` in tests).
- `findBy*`/`waitFor` wait up to 3 s (`src/test/setup.ts`): lazy route modules are transformed on first use, which can be slow in a parallel full run.
- Component tests render the **phone layout**: `src/test/setup.ts` stubs `window.matchMedia` so no media query matches (jsdom's own window is 1024px wide). Override `window.matchMedia` in a test for a desktop layout, or pass an explicit URL option such as `?layout=grid`.
- Default MSW handlers (`src/test/handlers.ts`): `GET /api/auth/me` → 401 (anonymous) and `GET /api/auth/antiforgery` (sets the `XSRF-TOKEN` cookie to `TEST_XSRF_TOKEN`), `GET /api/public/settings` (defaults). Use `signInAs('Trainer' | 'Client', overrides?)` from `src/test/auth.ts` for a signed-in user. Cookies and `localStorage` are cleared after each test.
- E2E tests seed data via API calls, not via UI, except for the flow under test.
- E2E tests run on a **mobile viewport** project (e.g. Playwright `devices['Pixel 7']`) in addition to desktop, since the UI is mobile-first.

## 3. CI (GitHub Actions)
Workflow: [`.github/workflows/ci.yml`](../.github/workflows/ci.yml), runs on PRs to `main` and pushes to `main` and `release`. PRs to `release` (only `main` → `release`) get no own run: their required checks come from the `main` push run on the same commit.
- `backend` job: restore (locked mode via `ContinuousIntegrationBuild=true`) → build (Release) → `dotnet format --verify-no-changes` → test (Docker available on `ubuntu-latest`).
- `frontend` job: `pnpm install --frozen-lockfile` → lint → `format:check` → typecheck → test → build.
- `container` job: `docker compose --profile app up -d --build` (production image + migration bundle against PostgreSQL) → smoke test (`/health`, SPA `index.html`, unknown `/api` route → 404).
- `e2e` job: docker compose up → run API → Playwright.
- `deploy` job (pushes to `release` only, after all other jobs pass): calls [`deploy.yml`](../.github/workflows/deploy.yml), see [deployment.md](deployment.md) §4.
- A PR can only be merged when all jobs pass (branch protection on `main` and `release` requires `Backend` and `Frontend`).
- Dependabot ([`.github/dependabot.yml`](../.github/dependabot.yml)) opens weekly PRs for NuGet, npm, Docker base images and GitHub Actions. Major updates come as separate PRs.
