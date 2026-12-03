# ADR-0011: Hosting — frontend on Vercel, API and database on Azure

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
Production hosting was undecided (roadmap M5-5). The frontend will be hosted on **Vercel**. The API and PostgreSQL will be hosted on **Azure**. [ADR-0004](0004-cookie-auth-same-origin.md) relies on the SPA and the API sharing one origin: `SameSite=Strict` cookies, antiforgery cookie-to-header tokens and no CORS. In that ADR the API served the SPA from `wwwroot`. Separate hosts would make them cross-origin unless we bridge them.

## Decision
- **Frontend**: the Vite build is deployed to Vercel as static files. SPA fallback (all non-`/api` routes → `index.html`) is configured in `frontend/vercel.json`.
- **Same origin through a Vercel rewrite**: `frontend/vercel.json` rewrites `/api/:path*` to the Azure API, for example `https://<api-host>/api/:path*`. The browser only talks to the Vercel/custom domain (`App:PublicBaseUrl`, for example `https://app.coachdili.ch`). Cookies, antiforgery and `credentials: 'same-origin'` therefore stay as described in ADR-0004 and [auth.md](../auth.md). **No CORS** is configured.
- **API**: Azure App Service for Containers (Linux) runs the API-only Docker image. The API no longer serves the SPA in production.
- **Database**: Azure Database for PostgreSQL – Flexible Server (PostgreSQL 17) with automated backups. The API connects over private networking or with firewall rules limited to the App Service. The connection string comes from App Service configuration or Key Vault.
- **Stripe webhooks** call the Azure API host directly (`https://<api-host>/api/webhooks/stripe`), not through Vercel. They are server-to-server, carry no cookie and are verified by signature.
- **Proxy trust**: the API enables `ForwardedHeaders` (`X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Host`) so rate limiting sees the real client IP. Only known proxies are trusted.
- **Locking down the origin**: users must not use the API host directly. The `__Host-` auth cookie is only ever set on the Vercel domain, so direct calls are unauthenticated anyway. M5-5 decides any further restriction of the API host (for example a shared-secret header added by Vercel middleware, or access restrictions). `/api/webhooks/*` and health checks must stay reachable.

## Consequences
- + Cookie auth, CSRF protection and the frontend API client stay unchanged. Dev (Vite proxy) and prod (Vercel rewrite) work the same way.
- + Frontend and backend deploy independently. Vercel preview deployments are possible, but they need their own API target, or they point at a staging API.
- − One extra network hop (Vercel edge → Azure) per API call. Long-running requests are bound by Vercel's proxy timeout.
- − Two hosting providers to operate. The API base URL lives in `vercel.json` (or per environment), and `App:PublicBaseUrl` must match the Vercel domain.
- − Because the frontend ships separately, a breaking API change can briefly show up while the two deployments are out of sync. Deploy the API first and keep changes backward-compatible across one release.
- Follow-up (M0-8 / M5-5): API-only Dockerfile, `vercel.json`, forwarded headers, restricting direct access to the API host, Azure resources (App Service, PostgreSQL Flexible Server, Key Vault), backups, CI deploy pipelines.
