# ADR-0010: Business settings stored in the database

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
Deadlines, booking limits and similar values must be adjustable by the trainer without a redeploy.

## Decision
- Business settings live in a single-row, strongly typed `PracticeSettings` aggregate in PostgreSQL.
- The trainer edits them in the admin UI.
- Code accesses them via `ISettingsProvider`, cached and invalidated on change.
- Secrets and infrastructure configuration stay in appsettings, environment variables or user-secrets and are **never** stored in the DB.
- Setting changes apply to future actions only.

Details: [settings.md](../settings.md).

## Consequences
- + No redeploy for business changes; settings are validated and audited.
- − Each new setting needs a migration (default value), UI and i18n work.
- − Caching must be revisited if more than one app instance runs.
