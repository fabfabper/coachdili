# ADR-0002: CQRS with self-written dispatcher (no MediatR)

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
MediatR switched to a commercial licence (v13+). We want CQRS (separate command/query handlers, cross-cutting pipeline) without licence costs or runtime reflection magic.

## Decision
Own minimal abstractions `ICommand`, `ICommand<T>`, `IQuery<T>` and matching handler interfaces in `Application/Abstractions/Messaging`. Handlers are registered via Scrutor assembly scanning; cross-cutting concerns are Scrutor **decorators** (logging, validation, transaction). Endpoints inject handler interfaces directly — no `ISender`/`IMediator`.

## Consequences
- + No licence dependency, explicit dependencies visible in endpoint signatures, easy to debug.
- − No built-in notifications/streaming; domain events use a small own `IDomainEventHandler<T>` dispatcher.
- Do **not** add MediatR, Mediator (source generator), Wolverine or similar without a new ADR.
