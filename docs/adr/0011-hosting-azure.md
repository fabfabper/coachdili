# ADR-0011: Hosting on Azure as a single deployable

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
Production hosting was undecided (roadmap M6-5). CoachDili serves one trainer and their clients, who are mostly in Switzerland. [ADR-0004](0004-cookie-auth-same-origin.md) needs the SPA and the API on the same origin. The API already serves the built SPA from `wwwroot`. We also considered hosting the frontend on Vercel, with `/api` rewritten to Azure. We rejected that because it adds a second provider, an extra proxy hop on every API call, frontend and API deployments that can drift apart, an API host reachable directly, and personal data passing through a third party, all with little benefit at this scale.

## Decision
- **One deployable**: the multi-stage Docker image builds the frontend, copies it into the API `wwwroot` and publishes the API (M0-8). The API serves `/api/*` and the SPA fallback. Same origin, no CORS.
- **Compute**: Azure App Service for Containers (Linux) in **Switzerland North**. One instance, because the settings cache is in-memory (see [settings.md](../settings.md)). The image is stored in Azure Container Registry.
- **Database**: Azure Database for PostgreSQL – Flexible Server (PostgreSQL 17) in Switzerland North, burstable tier, automated backups. Access is restricted to the App Service through VNet integration or firewall rules.
- **Secrets**: Azure Key Vault (connection string, Stripe keys, SMTP), referenced from App Service configuration through a managed identity.
- **Custom domain** with a managed TLS certificate. `App:PublicBaseUrl` is set to that domain.
- **Migrations**: the EF migration bundle runs in the deploy pipeline before the new image is activated.
- **CI/CD**: a GitHub Actions workflow (OIDC to Azure) builds and pushes the image, runs migrations, then deploys.
- **Stripe webhooks** go to `https://<domain>/api/webhooks/stripe`.

## Consequences
- + One provider, one pipeline, one artifact. Frontend and API are always on the same version.
- + App and data stay in Switzerland, which simplifies DSG/GDPR documentation (M6-4).
- + Cookie auth, CSRF and the frontend API client work exactly as in ADR-0004.
- − No global CDN for static assets (acceptable for a local client base; Azure Front Door can be added later).
- − No automatic preview deployments per PR. A staging slot can be added if needed.
- − Scaling beyond one instance first needs a distributed settings cache (new ADR).
- Follow-up (M6-5): provision resources (preferably as Bicep in `infra/`), forwarded headers if Front Door is ever added, deploy workflow, backup/restore test.

## Implementation notes (M6-5, 2026-12-09)
- Resources are provisioned with Bicep in `infra/`. The runbook is [deployment.md](../deployment.md).
- Database access uses **firewall rules** (App Service outbound IPs, plus a temporary rule for the deploy runner while migrations run), not VNet integration. This keeps the migration step on GitHub-hosted runners simple; the database still requires TLS and is not open to all of Azure.
- The public URL setting is `App:BaseUrl` (not `App:PublicBaseUrl`).
- App Service terminates TLS, so `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` is set.
- Production email: Infomaniak SMTP with `info@coachdili.ch`.
