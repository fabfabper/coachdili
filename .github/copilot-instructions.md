# Copilot instructions — CoachDili

**Read [AGENTS.md](../AGENTS.md) first.** It is the single source of truth for stack, structure, commands, working rules and Definition of Done. Topic docs live in [docs/](../docs/).

Essentials (summary of AGENTS.md):
- Personal-trainer app: trainer + clients. MVP = client management, packages/single sessions & payments (Stripe + manual), scheduling, practice settings. Business rules: [docs/domain.md](../docs/domain.md).
- Backend: .NET 10, Clean Architecture (Domain → Application → Infrastructure/Api), CQRS with own dispatcher (**no MediatR/AutoMapper**), `Result` pattern instead of exceptions, EF Core + PostgreSQL.
- Auth: ASP.NET Core Identity, cookie auth, same-origin SPA, antiforgery header `X-XSRF-TOKEN`. Every endpoint declares its authorization.
- Frontend: React + TS strict + Vite + pnpm, TanStack Query, react-hook-form + zod, react-i18next (de + en), generated API types. **Mobile-first UI** (phone layout first, `min-width` media queries only). Styling: Tailwind CSS + shadcn/ui **only inside `src/shared/ui`** (wrappers); features use the wrappers + CSS Modules with theme tokens; change the look only in `shared/ui/tokens.css` (ADR-0006).
- Payments: Stripe Checkout (redirect) via `IPaymentGateway` + verified webhooks; manual payments too. See [docs/payments.md](../docs/payments.md).
- Business settings (deadlines, limits, currency, time zone) live in the DB and are editable in the admin UI. Never hard-code them. See [docs/settings.md](../docs/settings.md).
- Code and docs in English; all user-facing text via i18n keys in `de` and `en`.
- Tests are mandatory for every change (see [docs/testing.md](../docs/testing.md)).
- Pick work from [docs/roadmap.md](../docs/roadmap.md); one task per PR; tick it off when done.
