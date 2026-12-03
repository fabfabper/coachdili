---
applyTo: "**/*Tests/**,**/*.test.ts,**/*.test.tsx,frontend/e2e/**"
---
# Test instructions

Follow [docs/testing.md](../../docs/testing.md).
- Backend: xUnit v3 + Shouldly + NSubstitute; naming `Method_Scenario_ExpectedResult`; `FakeTimeProvider` for time; real PostgreSQL via Testcontainers for integration tests (no EF InMemory/SQLite).
- Frontend: Vitest + Testing Library (query by role/label) + MSW; Playwright for E2E.
- No `Task.Delay`/sleeps; deterministic data via builders.
