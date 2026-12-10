# Deployment (production)

How CoachDili runs in production and how to deploy it. The decision behind it is [ADR-0011](adr/0011-hosting-azure.md).

## 1. Overview

| Piece | Where | Notes |
|---|---|---|
| Infrastructure as code | [`infra/main.bicep`](../infra/main.bicep), [`infra/main.bicepparam`](../infra/main.bicepparam) | Provisioned with [`infra/deploy.sh`](../infra/deploy.sh). Idempotent, safe to re-run. |
| Resource group | `rg-coachdili-prod`, Switzerland North | All resources below. Names end with a stable suffix derived from the resource group. |
| App | App Service plan **B1** (Linux), one instance, **Always On** | Always On keeps the background services running (outbox, Stripe inbox, hold expiry). |
| Image | Azure Container Registry (Basic), `coachdili:<git sha>` | Pulled with the app's managed identity (`AcrPull`). |
| Database | PostgreSQL 17 Flexible Server, Burstable **B1ms**, 32 GB (auto-grow), backups 14 days | Public endpoint, **firewall only allows the App Service outbound IPs** (rules managed by `deploy.sh`, which adds missing ones). TLS required (`SSL Mode=Require`). No "allow all Azure services". |
| Secrets | Key Vault (RBAC, soft delete + purge protection) | Referenced from app settings via `@Microsoft.KeyVault(...)`, resolved with the app's managed identity. |
| Logs | Log Analytics (30 days, 0.15 GB/day cap, i.e. within the free 5 GB/month) | App console and platform logs, PostgreSQL logs. No per-request HTTP logs (volume). |
| Budget | CHF 50/month on the resource group | Email to `info@coachdili.ch` at 80 % actual and 100 % forecasted cost. |
| TLS / domain | `coachdili.ch` and `www.coachdili.ch`, free App Service managed certificates | `App:BaseUrl` = `https://coachdili.ch`. |
| Email | Infomaniak SMTP, `mail.infomaniak.com:587` (STARTTLS), sender and login `info@coachdili.ch` | Password in Key Vault (`smtp-password`). |
| CI/CD | [`.github/workflows/deploy.yml`](../.github/workflows/deploy.yml) | OIDC to a user-assigned managed identity (no stored Azure credentials). The federated credential trusts GitHub's **immutable subject** `repo:fabfabper@142415316/coachdili@1482533517:environment:production` (owner and repository IDs, `githubRepository` in `main.bicepparam`). Plain `owner/name` does not match (`AADSTS700213`). |

Approximate cost: about CHF 34 per month (App Service ~12, PostgreSQL compute ~13.5 + storage ~4, registry ~4, logs and Key Vault ~0). Everything is already at the smallest tier that supports Always On, custom-domain TLS and Swiss data residency.

### App settings (set by Bicep)

| Setting | Value |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`. App Service terminates TLS; this makes the app see `https` and the real client IP (rate limiting). |
| `ConnectionStrings__Database` | Key Vault `database-connection-string` (written by Bicep) |
| `App__BaseUrl`, `Email__FromAddress`, `Smtp__Host/Port/UseSsl/UserName` | From `main.bicepparam` |
| `Smtp__Password` | Key Vault `smtp-password` |
| `Seed__TrainerEmail` | `TRAINER_EMAIL` (default `info@coachdili.ch`) |
| `Seed__TrainerPassword`, `Stripe__SecretKey`, `Stripe__WebhookSecret` | Key Vault `seed-trainer-password`, `stripe-secret-key`, `stripe-webhook-secret`. **Only added once the secret exists.** An unresolved reference would reach the app as a literal string. |

Business settings (deadlines, currency, time zone, …) are **not** app settings. They live in the database and are edited in the admin UI ([settings.md](settings.md)).

## 2. First-time setup

Prerequisites: Azure subscription with **Owner** rights (the template creates role assignments), [Azure CLI](https://aka.ms/azcli), `gh` CLI logged in to this repository.

```bash
az login
infra/deploy.sh
```

The script:

1. Creates the resource group and deploys `main.bicep` (the first run takes 10–15 minutes because of PostgreSQL).
2. Generates the PostgreSQL admin password once and stores it in Key Vault (`postgres-admin-password`). Later runs read it from there.
3. Prompts for missing secrets: `smtp-password` (required), then `stripe-secret-key`, `stripe-webhook-secret` and `seed-trainer-password` (Enter skips). If new optional secrets were added, it deploys again so the app settings reference them.
4. Restarts the app so Key Vault references are reloaded.
5. Creates the GitHub environment **production** and sets its variables: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `AZURE_RESOURCE_GROUP`, `ACR_NAME`, `WEBAPP_NAME`, `POSTGRES_SERVER_NAME`, `KEY_VAULT_NAME`, `APP_URL`.
6. Prints the DNS records for §3.

Then:

- In GitHub → Settings → Environments → **production**, add yourself as a *required reviewer* and limit deployment branches to `release`. These are recommended.
- Run the **Deploy** workflow once on the `release` branch (Actions → Deploy → *Run workflow* → branch `release`). Until then the app shows a Microsoft sample placeholder image.
- Log in at `https://<app>.azurewebsites.net` with the seeded trainer. After the first successful login you can delete the `seed-trainer-password` secret and re-run `infra/deploy.sh`. The seeder never changes an existing trainer ([auth.md](auth.md) §5).

## 3. Custom domain (coachdili.ch)

1. In the Infomaniak DNS zone of `coachdili.ch`, create the records printed by `deploy.sh`:

   | Name | Type | Value |
   |---|---|---|
   | `@` | A | inbound IP of the web app |
   | `asuid` | TXT | `customDomainVerificationId` |
   | `www` | CNAME | `<app>.azurewebsites.net` |
   | `asuid.www` | TXT | `customDomainVerificationId` |

   Keep the existing **MX/SPF/DKIM** records of the Infomaniak mailbox. Make sure the SPF record allows Infomaniak (`include:spf.infomaniak.ch`) so emails from `info@coachdili.ch` are not marked as spam.
2. Wait until the records resolve (`dig +short coachdili.ch`, `dig +short TXT asuid.coachdili.ch`).
3. Bind the domains and issue the certificates:

   ```bash
   CUSTOM_HOST_NAMES=coachdili.ch,www.coachdili.ch infra/deploy.sh
   ```

   Always pass `CUSTOM_HOST_NAMES` on later runs too. Without it, Bicep does not remove existing bindings, but `APP_URL` falls back to the default host name.
   Each run re-applies the bindings (first without, then with the certificate), so HTTPS on the custom domain can be unavailable for a few seconds. Run it outside busy hours.

## 4. Deploying the app

Branches: `main` is the default branch where all feature PRs land. Production is deployed **only from `release`**. To release, open a PR `main` → `release` and merge it once CI is green. The PR has no CI run of its own: its checks come from the `main` push run on the same commit.

[`deploy.yml`](../.github/workflows/deploy.yml) runs as the last job (**Deploy**) of every **CI** run on a push to `release`, after all other jobs passed. It can also be run manually on `release`. Runs from other branches are skipped (the `production` environment only allows `release`). It is not a `workflow_run` trigger, because such runs always use the default branch `main`:

1. Builds the [Dockerfile](../Dockerfile) and pushes `coachdili:<sha>` to the registry.
2. Opens a temporary PostgreSQL firewall rule for the runner IP.
3. Runs the EF Core migration bundle (`/app/efbundle`) from the new image. The firewall rule is removed afterwards, even on failure.
4. Switches the web app to the new image (short restart, about 30–60 s downtime).
5. Smoke test: `/health`, SPA shell, running image = new image.

Migrations run **before** the new version starts, while the old version is still serving. Migrations must therefore stay backward compatible with the previous release (expand → deploy → contract). Example: add a column in one release, start using it, drop the old one in a later release.

**Rollback:** re-run the *Deploy* job of an older successful CI run on `release`, or revert on `release` (the push triggers a new deploy). This does **not** revert migrations. If a migration was the problem, fix forward or restore the database (§6).

## 5. Changing secrets and settings

- Secret: `az keyvault secret set --vault-name <kv> --name <name> --value …`, then `infra/deploy.sh` (or `az webapp restart`) so the app reloads Key Vault references.
- Non-secret configuration: edit `infra/main.bicepparam` in a PR, then run `infra/deploy.sh`.
- Never put secrets into `main.bicepparam`, app settings in the portal, or git.

## 6. Backups and restore test

- Automated backups: daily full + transaction logs, **14 days** point-in-time restore.
- Restore always goes to a **new** server:

  ```bash
  az postgres flexible-server restore --resource-group rg-coachdili-prod \
    --name psql-coachdili-restore-test --source-server <psql-server> --restore-time "<UTC ISO time>"
  ```

- **Restore test (do it once before go-live, then twice a year):** restore to a new server, connect with the admin login (add a firewall rule for your IP), check row counts of `app.clients`, `app.appointments`, `app.payments`, then delete the test server.
- To really switch to a restored server, update the `database-connection-string` secret to the new host, adjust the firewall rules, and restart the app.

## 7. Go-live checklist

Infrastructure being ready does not mean the app is ready for real clients. Before switching Stripe to live mode:

- [ ] M6-3 security review done (CSP, HSTS, …) and M6-4 privacy/terms pages published.
- [ ] Restore test (§6) done once.
- [ ] Trainer logged in, seed password secret removed, practice settings reviewed in the admin UI.
- [ ] Test email (e.g. password reset) arrives from `info@coachdili.ch` and is not marked as spam.
- [ ] **Stripe live mode** ([payments.md](payments.md)):
  - [ ] Webhook endpoint `https://coachdili.ch/api/webhooks/stripe` with the events from payments.md, its signing secret stored as `stripe-webhook-secret`.
  - [ ] Live secret key stored as `stripe-secret-key` (restricted key if possible).
  - [ ] Only instant payment methods enabled (cards, Apple Pay / Google Pay, TWINT; see payments.md), branding (logo, colours), business name, statement descriptor.
  - [ ] Email receipts enabled.
  - [ ] One real purchase with a small amount, then a refund.

## 8. Troubleshooting

- **App does not start:** Log Analytics → `AppServiceConsoleLogs`, or `az webapp log tail -g rg-coachdili-prod -n <app>`. Startup validation errors name the missing option (e.g. `Smtp:Host`).
- **Key Vault reference not resolved:** Portal → Web app → Environment variables shows the reference status. Usually the secret is missing or the role assignment is still propagating; re-run `deploy.sh` after a few minutes.
- **Database connection refused:** the App Service outbound IPs changed (e.g. after a plan change). Re-run `deploy.sh`; it adds rules for any new IPs.
- **Deploy fails at `azure/login` with `AADSTS700213`:** the OIDC subject GitHub sends (shown in the log) differs from the federated credential. Set `githubRepository` in `main.bicepparam` to the `owner@ownerId/name@repoId` part of that subject and re-run `deploy.sh`.
