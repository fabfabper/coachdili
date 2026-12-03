# ADR-0003: `IAppDbContext` instead of repositories

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
Repository-per-aggregate adds a lot of boilerplate, and generic repositories hide EF Core's query capabilities. The app has a single database and no plan to replace EF Core.

## Decision
Application defines `IAppDbContext` exposing `DbSet<T>` for aggregate roots and `SaveChangesAsync`. Application references `Microsoft.EntityFrameworkCore` (no provider). Infrastructure's `AppDbContext` implements it. Handlers use LINQ directly; `SaveChangesAsync` is only called by the `TransactionDecorator`.

## Consequences
- + Less code, full LINQ power for projections in queries.
- − Application depends on EF Core abstractions; handler tests that need data use integration tests (Testcontainers) rather than mocked DbSets.
- Provider-specific code (Npgsql, raw SQL) stays in Infrastructure.
