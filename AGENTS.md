# AGENTS.md — CoachDili

Primary entry point for **all AI coding agents** (Copilot, Claude, Codex, Cursor, …) and human contributors.
Read this file first, then the documents linked below that are relevant to your task.

## 1. What we are building

CoachDili is a web app for a **personal trainer** and their **clients**.

- The **trainer** manages clients, sells session packages and single sessions, records manual payments, schedules appointments and configures the practice (deadlines, limits, …) in an admin UI.
- **Clients** log in to buy packages and single sessions online (**Stripe**), book/cancel sessions (with a credit, or book & pay in one step) and see their appointments, credits and payments.
- MVP scope: **Client management · Products, packages & payments (Stripe + manual) · Scheduling · Practice settings** (see [docs/roadmap.md](docs/roadmap.md)).
- UI languages: **German (default) and English** (i18n from day one).
- The UI is built **mobile-first**: clients mainly use phones (see [docs/frontend.md](docs/frontend.md) §7). Design: flat editorial (Soft Linen, Harbor Navy, Candy Pink highlight, condensed uppercase headings), light + dark, all design tokens in `frontend/src/shared/ui/tokens.css` (§7a).
- PWA support is planned for later — keep the frontend PWA-ready (see [docs/frontend.md](docs/frontend.md)).

## 2. Tech stack (decided)

| Area | Choice |
|---|---|
| Backend | .NET 10 (LTS), ASP.NET Core Minimal APIs, C# latest |
| Architecture | Clean Architecture + CQRS with a **self-written lightweight dispatcher** (no MediatR) |
| Auth | ASP.NET Core Identity, **cookie auth**, SPA served same-origin (BFF style) |
| Database | PostgreSQL 17 via EF Core + Npgsql |
| Payments | **Stripe Checkout** (hosted, redirect) via `Stripe.net`, webhooks with inbox pattern — see [ADR-0009](docs/adr/0009-stripe-checkout.md) |
| Business settings | Stored in the **database**, editable by the trainer — see [ADR-0010](docs/adr/0010-settings-in-database.md) |
| Frontend | React 19 + TypeScript (strict) + Vite, pnpm |
| Frontend libs | React Router, TanStack Query, react-hook-form + zod, react-i18next, openapi-fetch (generated types) |
| Styling | **Tailwind CSS v4 + shadcn/ui**, only inside `frontend/src/shared/ui` (wrappers); central theme in `shared/ui/tokens.css` (flat editorial, light + dark) — see [ADR-0006](docs/adr/0006-styling-tailwind-shadcn.md) |
| Tests | xUnit v3, Shouldly, NSubstitute, Testcontainers (PostgreSQL), NetArchTest · Vitest, Testing Library, MSW, Playwright |
| Hosting | **Azure**, one Docker image (API serves the SPA) on App Service + PostgreSQL Flexible Server, Switzerland North — see [ADR-0011](docs/adr/0011-hosting-azure.md) |
| Local infra | Docker Compose (PostgreSQL, Mailpit, optional Stripe CLI). .NET Aspire may be added later. |

**Forbidden dependencies** (licence or architecture reasons): MediatR, AutoMapper, FluentAssertions (v8+), MassTransit (v9+), UI component/CSS frameworks other than Tailwind CSS + shadcn/ui (MUI, Chakra, Mantine, Bootstrap, styled-components, … — see ADR-0006), Redux, Moment.js, Stripe.js / `@stripe/*` frontend packages (Checkout is a redirect).
Adding any **new** NuGet/npm dependency requires a note in the PR description explaining why.

## 3. Repository layout

```
/
├── AGENTS.md                  ← you are here
├── docker-compose.yml         ← local PostgreSQL + Mailpit
├── infra/                     ← Azure Bicep templates + deploy.sh (production, see docs/deployment.md)
├── backend/
│   ├── CoachDili.slnx
│   ├── Directory.Build.props  ← shared MSBuild settings (nullable, warnings as errors, …)
│   ├── Directory.Packages.props ← central package management
│   ├── src/
│   │   ├── CoachDili.Domain/
│   │   ├── CoachDili.Application/
│   │   ├── CoachDili.Infrastructure/
│   │   └── CoachDili.Api/
│   └── tests/
│       ├── CoachDili.Domain.Tests/
│       ├── CoachDili.Application.Tests/
│       ├── CoachDili.Api.IntegrationTests/
│       └── CoachDili.ArchitectureTests/
├── frontend/                  ← Vite + React app
└── docs/                      ← architecture, domain, conventions, ADRs, roadmap
```

> The repository currently contains documentation only. Milestone **M0** in [docs/roadmap.md](docs/roadmap.md) scaffolds the structure above.

## 4. Documentation map

| Read when you… | Document |
|---|---|
| touch any backend code | [docs/architecture.md](docs/architecture.md), [docs/backend.md](docs/backend.md) |
| touch domain logic / business rules | [docs/domain.md](docs/domain.md) |
| touch orders, payments, Stripe, refunds | [docs/payments.md](docs/payments.md) |
| need a deadline/limit/threshold, or add a setting | [docs/settings.md](docs/settings.md) |
| touch login, users, roles, permissions | [docs/auth.md](docs/auth.md) |
| add/change HTTP endpoints | [docs/api.md](docs/api.md) |
| touch frontend code | [docs/frontend.md](docs/frontend.md) |
| write tests | [docs/testing.md](docs/testing.md) |
| pick the next task | [docs/roadmap.md](docs/roadmap.md) |
| touch hosting, infra/, the deploy workflow or production config | [docs/deployment.md](docs/deployment.md) |
| wonder *why* something is the way it is | [docs/adr/](docs/adr/) |

## 5. Commands

Prerequisites: .NET 10 SDK, Node 22 LTS, pnpm 10+, Docker.

```bash
# infrastructure
docker compose up -d                                  # PostgreSQL :5432, Mailpit UI :8025
docker compose --profile stripe up -d stripe-cli      # optional: forward Stripe test webhooks (needs STRIPE_API_KEY in .env)
docker compose --profile app up -d --build            # optional: production image (SPA + API) on http://localhost:8080, runs the migration bundle first

# backend (from /backend)
dotnet build
dotnet test                                           # needs Docker (Testcontainers)
dotnet run --project src/CoachDili.Api                # API on https://localhost:7100
dotnet format --verify-no-changes
dotnet tool restore                                   # once: installs the repo-local dotnet-ef
dotnet ef migrations add <Name> -p src/CoachDili.Infrastructure -s src/CoachDili.Api -o Persistence/Migrations

# frontend (from /frontend)
pnpm install
pnpm dev                                              # Vite on http://localhost:5173, proxies /api → backend
pnpm build
pnpm test                                             # Vitest
pnpm lint && pnpm typecheck
pnpm format                                           # Prettier (pnpm format:check in CI)
pnpm generate:api                                     # regenerate src/shared/api/schema.d.ts from backend OpenAPI (backend must be running)
pnpm e2e                                              # Playwright (requires backend + db running)

# production infrastructure (Azure, see docs/deployment.md)
az login && infra/deploy.sh                           # provision/update; app deploys run via .github/workflows/deploy.yml
```

These commands become valid after milestone M0. If a command fails because it does not exist yet, implement it as part of M0, not ad hoc.

## 6. Working rules for agents

1. **One task = one branch = one PR.** Pick tasks from [docs/roadmap.md](docs/roadmap.md) in order unless told otherwise. Branch name: `feat/<task-id>-short-name`, `fix/…`, `chore/…`, `docs/…`. PRs target `main` (default branch). Production deploys only from `release` (PR `main` → `release`, see [docs/deployment.md](docs/deployment.md) §4).
2. **Respect the dependency rule** (see architecture). Architecture tests will fail the build if you violate it.
3. **Vertical slices.** A feature = domain + application (command/query + validator + handler) + endpoint + tests + frontend + i18n keys (de + en).
4. **Tests are part of the task.** Domain rules → unit tests. Handlers → application tests. Endpoints → integration tests. See [docs/testing.md](docs/testing.md).
5. **Never** edit generated files by hand (`Migrations/*.Designer.cs`, `frontend/src/shared/api/schema.d.ts`). Regenerate them.
6. **Never** commit secrets. Local secrets go in `dotnet user-secrets` or `.env.local` (git-ignored).
7. **Keep docs in sync.** If you change a business rule, endpoint contract, convention or decision, update the matching doc / add an ADR in the same PR.
8. **Unclear business rule?** Do not invent one silently. Check the *Open questions* in [docs/domain.md](docs/domain.md); if it is not answered, implement the documented default and mention it in the PR, or ask.
9. Commit messages: [Conventional Commits](https://www.conventionalcommits.org/) (`feat(clients): add client archive endpoint`).
10. Code, identifiers, comments, commits and docs are in **English**. User-facing text only via i18n keys (de + en).
11. **No hard-coded business values.** Deadlines, limits, buffers, currency and time zone come from the practice settings in the DB (`ISettingsProvider`). Secrets (Stripe keys, connection strings, SMTP) stay in configuration and never go into the DB, the frontend, or git.
12. **Payments:** never mark anything as paid except through a verified Stripe webhook (or a manual payment recorded by the trainer). Never call real Stripe in automated tests.

## 7. Definition of Done

- [ ] `dotnet build` with zero warnings, `dotnet test` green, `dotnet format --verify-no-changes` clean
- [ ] `pnpm lint`, `pnpm typecheck`, `pnpm test` green
- [ ] New/changed endpoints covered by integration tests and visible in OpenAPI; frontend API types regenerated
- [ ] Authorization explicitly defined for every new endpoint
- [ ] EF migration added if the model changed (and it applies cleanly to an empty DB)
- [ ] All new UI strings exist in `de` **and** `en`
- [ ] New business thresholds added as settings (migration default + admin UI + i18n), not as constants
- [ ] Docs/ADRs updated where relevant
