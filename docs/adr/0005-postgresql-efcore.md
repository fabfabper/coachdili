# ADR-0005: PostgreSQL with EF Core

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
Relational data with strong consistency needs (credits, overlapping appointments, payments).

## Decision
PostgreSQL 17, EF Core with Npgsql provider, snake_case naming, schemas `identity` and `app`, `xmin` for optimistic concurrency, `timestamptz` for all instants. Migrations live in Infrastructure; production applies them with an EF migration bundle before the app starts. Integration tests use real PostgreSQL via Testcontainers (no InMemory/SQLite provider).

## Consequences
- + Tests run against the real engine; exclusion/unique constraints can back domain rules (e.g. unique client email via functional index on `lower(email)`).
- − Tests require Docker.
