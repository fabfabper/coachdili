---
applyTo: "frontend/**"
---
# Frontend instructions

Follow [docs/frontend.md](../../docs/frontend.md). Key rules:

- Feature folders under `src/features/<feature>`; shared code in `src/shared`. No cross-feature deep imports (only via `index.ts`).
- Server data only through TanStack Query hooks in the feature's `api.ts` using the typed `openapi-fetch` client from `shared/api/client.ts`. Never call `fetch` in components.
- Never edit `src/shared/api/schema.d.ts`; run `pnpm generate:api`.
- Forms: react-hook-form + zod; map ProblemDetails `errors` back to fields; error messages are i18n keys.
- No hard-coded user-facing strings — add keys to **both** `locales/de` and `locales/en`. Backend error codes are translated in `errors.json`.
- Styling: no UI/CSS library (ADR-0006 pending). Use the wrappers in `src/shared/ui/` and design tokens; create a new wrapper there if needed.
- Accessible markup; loading, empty and error states for every data view.
- **Mobile-first** (docs/frontend.md §7): base CSS is the phone layout (works at 320px), enhance only with `@media (min-width: 40rem | 64rem)`, never `max-width`; tap targets ≥ `var(--tap-target-min)`; no hover-only UI; form controls ≥ 1rem font with proper `type`/`inputmode`/`autocomplete`.
- Never store auth data in `localStorage`; auth is cookie-based.
- Payments: redirect to the Stripe Checkout URL returned by the API. No Stripe.js or card fields. Confirm payment by polling the order status, never from the redirect alone.
- No hard-coded business values (deadlines, currency, limits). Read them from settings APIs.
- Tests: Vitest + Testing Library + MSW; query by role/label.
