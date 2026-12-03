# ADR-0001: Clean Architecture with feature-first folders

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
The app is developed largely by AI agents. Agents need clear, mechanically checkable boundaries so that changes stay consistent and business rules do not leak into endpoints or persistence code.

## Decision
Four projects: Domain, Application, Infrastructure, Api, with dependencies pointing inward (see [architecture.md](../architecture.md)). Inside each project, code is organized **by feature** (Clients, Packages, Payments, Appointments, Scheduling), and inside Application by **use case folder**.
Layer rules are enforced by architecture tests (NetArchTest).

## Consequences
- + Predictable location for every piece of code; easy for agents to follow existing examples.
- + Domain logic unit-testable without infrastructure.
- − More files/ceremony per feature than a simple layered app. Accepted for consistency.
