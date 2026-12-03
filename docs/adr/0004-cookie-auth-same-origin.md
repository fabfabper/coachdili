# ADR-0004: Identity cookie auth, SPA served same-origin

- **Status**: Accepted — production hosting part ("API hosts `wwwroot`") superseded by [ADR-0011](0011-hosting-vercel-azure.md). Same-origin is now achieved through a Vercel rewrite.
- **Date**: 2026-12-03

## Context
Users: one trainer and the trainer's clients. The only client is our own React SPA (later PWA). Storing bearer/JWT tokens in the browser exposes them to XSS; refresh-token handling adds complexity.

## Decision
ASP.NET Core Identity with **HttpOnly, Secure, SameSite=Strict cookie** authentication. The SPA is served from the same origin as the API (production: API hosts `wwwroot`; development: Vite proxy). CSRF is mitigated by SameSite=Strict plus antiforgery cookie-to-header tokens. Custom auth endpoints instead of `MapIdentityApi` because self-registration is not allowed (invitation only). Details in [auth.md](../auth.md).

## Consequences
- + No tokens in JavaScript, simple logout/revocation (security stamp), works in PWA standalone mode on the same origin.
- − Native mobile apps or third-party API clients would need a token flow later (new ADR).
- − Frontend and API must be deployed under the same origin.
