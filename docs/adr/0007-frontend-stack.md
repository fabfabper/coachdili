# ADR-0007: React + Vite SPA stack

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
The frontend is an authenticated app (no SEO needs) that should become a PWA later, served from the ASP.NET Core host.

## Decision
Client-side SPA with Vite + React + TypeScript (strict), React Router, TanStack Query for server state, react-hook-form + zod, react-i18next, types generated from the backend OpenAPI document (`openapi-typescript` + `openapi-fetch`). No SSR framework (Next.js/Remix framework mode). pnpm as package manager. Details in [frontend.md](../frontend.md).

## Consequences
- + Static build that the API can host; straightforward PWA via `vite-plugin-pwa` later.
- + Type-safe API contracts end to end.
- − No SSR; acceptable for an app behind login.
