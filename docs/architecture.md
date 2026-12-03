# Architecture

CoachDili uses **Clean Architecture** with **CQRS** in the application layer and a **same-origin SPA** frontend.

## 1. System overview

```
 Browser (React SPA, later PWA)
        │  HTTPS, same origin, auth cookie
        ▼
 ┌──────────────────────────────┐
 │ Vercel (static SPA)          │  dev:  Vite dev server instead of Vercel
 │  - /*      → index.html      │
 │  - /api/*  → rewrite ────────┼──┐
 └──────────────────────────────┘  │
        ┌──────────────────────────┘
        ▼
 ┌──────────────────────────────┐
 │ CoachDili.Api (ASP.NET Core) │  Azure App Service (container)
 │  - /api/*   Minimal APIs     │
 │  - /api/webhooks/stripe      │◄──── Stripe (webhooks, signed, direct to Azure)
 └──────┬───────────────┬───────┘
        ▼               ▼
  PostgreSQL 17     Stripe API (Checkout Sessions)   ·   SMTP (emails)
  (Azure Flexible Server)
```

- **Same origin** in every environment, so there is no CORS and cookie auth avoids third-party-cookie problems.
- **Production** ([ADR-0011](adr/0011-hosting-vercel-azure.md)): the frontend is deployed to **Vercel**. `frontend/vercel.json` adds the SPA fallback and rewrites `/api/*` to the API on **Azure App Service**. The database is **Azure Database for PostgreSQL – Flexible Server**. The API Docker image contains the API only. Stripe webhooks call the Azure host directly.
- **Development**: Vite (`:5173`) proxies `/api` to the API (`https://localhost:7100`). Developers open `http://localhost:5173`.

## 2. Layers and dependency rule

```
        Api  ─────────►  Infrastructure
         │                    │
         ▼                    ▼
      Application  ◄──────────┘
         │
         ▼
       Domain
```

Dependencies point **inward only**. `CoachDili.ArchitectureTests` (NetArchTest) enforces this.

| Project | May reference | Contains | Must NOT contain |
|---|---|---|---|
| **Domain** | nothing (BCL only) | Entities, aggregates, value objects, domain events, domain errors, enums, business rules | EF Core, ASP.NET, Identity, DTOs, I/O |
| **Application** | Domain, `Microsoft.EntityFrameworkCore` (see [ADR-0003](adr/0003-dbcontext-abstraction.md)), FluentValidation | Commands, queries, handlers, validators, DTOs, ports (`IAppDbContext`, `ICurrentUser`, `IIdentityService`, `IEmailSender`, `IPaymentGateway`, `ISettingsProvider`), dispatcher abstractions, decorators | Npgsql, ASP.NET Core, `HttpContext`, Identity types, Stripe SDK |
| **Infrastructure** | Application, Domain | `AppDbContext` (EF Core + Identity), entity configurations, migrations, Identity implementation, email, Stripe gateway + webhook inbox processing, settings cache, background jobs, outbox | Endpoints, business rules |
| **Api** | Application, Infrastructure (DI registration only) | `Program.cs`, endpoint groups, auth configuration, ProblemDetails mapping, OpenAPI, SPA hosting | Business logic, direct `AppDbContext` usage |

Each project exposes one DI extension method (`AddApplication()`, `AddInfrastructure(IConfiguration)`), called from `Program.cs`.

## 3. Request flow

```
HTTP request
 → Endpoint (Api)                : binds request, builds Command/Query, calls handler, maps Result → HTTP
 → Decorators (Application)      : wrap every handler
     → LoggingDecorator
     → ValidationDecorator       : FluentValidation → Result.Failure(ValidationError)
     → TransactionDecorator      : commands only; SaveChanges + dispatch domain events
 → Handler (Application)         : authorizes resource access, loads aggregates via IAppDbContext,
                                   calls domain methods, returns Result<T>
 → Domain                        : enforces invariants, raises domain events
```

## 4. CQRS dispatcher (self-written, no MediatR)

Located in `CoachDili.Application/Abstractions/Messaging/`.

```csharp
public interface ICommand;                       // handler returns Result
public interface ICommand<TResponse>;            // handler returns Result<TResponse>
public interface IQuery<TResponse>;              // handler returns Result<TResponse>

public interface ICommandHandler<in TCommand> where TCommand : ICommand
{ Task<Result> Handle(TCommand command, CancellationToken ct); }

public interface ICommandHandler<in TCommand, TResponse> where TCommand : ICommand<TResponse>
{ Task<Result<TResponse>> Handle(TCommand command, CancellationToken ct); }

public interface IQueryHandler<in TQuery, TResponse> where TQuery : IQuery<TResponse>
{ Task<Result<TResponse>> Handle(TQuery query, CancellationToken ct); }
```

- Handlers are registered by assembly scanning (Scrutor) in `AddApplication()`.
- Cross-cutting concerns are **decorators** registered with Scrutor's `Decorate` (order: Logging → Validation → Transaction → Handler).
- Endpoints inject the concrete handler interface directly, e.g. `ICommandHandler<CreateClientCommand, Guid>` — no `ISender`/service locator.
- Queries are read-only: `AsNoTracking()` and project straight to DTOs with `Select`.
- Domain events are dispatched **after** `SaveChanges` succeeds, in the same request (`IDomainEventHandler<TEvent>`). Application provides `IDomainEventDispatcher`; Infrastructure collects the events from tracked `IAggregateRoot`s on save and calls it. Side effects towards external systems (emails) are written to an **outbox** table and processed by a background service.

## 5. Result & error handling

- Expected failures (validation, not found, conflict, business rule violation, forbidden) are returned as `Result` / `Result<T>` carrying an `Error(Code, Description, ErrorType)` — **no exceptions for control flow**.
- `ErrorType` → HTTP: `Validation` 400, `NotFound` 404, `Conflict` 409, `Problem` 422 (business rule), `Forbidden` 403, `Unavailable` 503 (external provider such as Stripe down), `Failure` 500.
- Errors are rendered as RFC 9457 **ProblemDetails**; validation errors include an `errors` dictionary. The error `code` (e.g. `Clients.EmailAlreadyInUse`) is included as extension `code` so the frontend can map it to an i18n key.
- Unexpected exceptions → global `IExceptionHandler` → 500 ProblemDetails without internal details.
- Errors are defined as static members per aggregate: `ClientErrors.NotFound(id)`, `ClientPackageErrors.NoCreditsLeft`.

## 6. Cross-cutting decisions

| Topic | Decision |
|---|---|
| IDs | Strongly typed IDs (`readonly record struct ClientId(Guid Value)`) created with `Guid.CreateVersion7()`; EF value converters. Plain `Guid` in DTOs/URLs. |
| Time | `DateTimeOffset` stored as `timestamptz` (UTC). Inject `TimeProvider` — never `DateTime.Now`/`UtcNow`. Business time zone = setting `Practice.TimeZone` (default `Europe/Zurich`). |
| Money | `Money` value object (`decimal Amount`, `string Currency` ISO 4217). Currency = setting `Practice.Currency` (default `CHF`). Never `double`/`float`. Conversion to Stripe minor units only in Infrastructure. |
| Business settings | Stored in the DB (`PracticeSettings`), editable by the trainer, read via `ISettingsProvider` — see [settings.md](settings.md). Never hard-code thresholds or read them from `IOptions`. |
| Payments | Stripe Checkout via `IPaymentGateway`; webhooks → inbox table → idempotent processing — see [payments.md](payments.md). |
| Auditing | `CreatedAt/By`, `ModifiedAt/By` set by an EF `SaveChangesInterceptor` using `ICurrentUser`. |
| Deletion | Clients are **archived**, not deleted. Personal-data erasure (GDPR / Swiss DSG) is a separate, explicit feature. |
| Concurrency | PostgreSQL `xmin` row version on `Appointment`, `ClientPackage`, `Order` and `PracticeSettings`. Slot overlap is additionally protected by a PostgreSQL exclusion constraint on blocking appointments (`tstzrange` + `btree_gist`), so concurrent bookings cannot both succeed. The constraint covers the raw `[Start, End)` range of `Scheduled`/`PendingPayment` rows; the buffer is checked in the domain. Booking handlers expire stale holds in the requested range before inserting. `DbUpdateConcurrencyException` → 409. |
| Logging | `ILogger` + OpenTelemetry. **No PII** (names, emails, phone, health notes) in logs. |
| Config (infrastructure) | Options pattern with `ValidateDataAnnotations().ValidateOnStart()` for infrastructure values only (connection strings, Stripe keys, SMTP, URLs). Secrets: user-secrets locally, env vars in production — never in the DB. |
| Background jobs | `BackgroundService`s in Infrastructure: outbox (emails), Stripe event inbox, hold expiry. Each runs work in its own DI scope and must be safe to run concurrently with requests. |
| DB naming | snake_case (`EFCore.NamingConventions`). |
| Mapping | Manual (`Select` projections / small extension methods). No AutoMapper. |
