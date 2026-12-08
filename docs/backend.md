# Backend conventions (.NET)

Read [architecture.md](architecture.md) first.

## 1. Solution settings
- Target `net10.0`, SDK pinned in `/global.json`.
- `Directory.Build.props`: `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, `InvariantGlobalization=false` (we need `de-CH`/`de`/`en` cultures).
- `Directory.Packages.props`: **central package management** — versions only there, never in `.csproj`.
- Solution file format: `.slnx`.

## 2. Folder structure (feature-first inside each layer)

```
CoachDili.Domain/
  Abstractions/        Entity, AggregateRoot, IDomainEvent, IStronglyTypedId, Result, Error
  Clients/             Client.cs, ClientId.cs, ClientStatus.cs, ClientErrors.cs, Events/
  Packages/            Package.cs (products: packages + single sessions), ClientPackage.cs, …
  Orders/              Order.cs, OrderStatus.cs, OrderErrors.cs
  Payments/
  Appointments/
  Scheduling/          AvailabilityRule.cs, TimeOff.cs, SlotCalculator.cs (pure domain service)
  Settings/            PracticeSettings.cs (+ grouped value objects)
  Common/              Money.cs, Email.cs, DateRange.cs

CoachDili.Application/
  Abstractions/
    Messaging/         ICommand, IQuery, handlers, decorators
    Data/              IAppDbContext
    Identity/          ICurrentUser, IIdentityService
    Email/             IEmailSender, IEmailModel (one record per kind of email)
    Payments/          IPaymentGateway
    Settings/          ISettingsProvider, PracticeSettingsDto
  Clients/
    CreateClient/      CreateClientCommand.cs, CreateClientCommandHandler.cs, CreateClientCommandValidator.cs
    GetClients/        GetClientsQuery.cs, GetClientsQueryHandler.cs, ClientListItemDto.cs
    …
  Appointments/ …
  DependencyInjection.cs

CoachDili.Infrastructure/
  Persistence/
    AppDbContext.cs
    Configurations/    one IEntityTypeConfiguration<T> per entity
    Interceptors/      AuditingInterceptor, DomainEventsInterceptor
    Migrations/
    Seeding/
  Identity/            ApplicationUser, IdentityService, CurrentUser
  Email/               OutboxEmailSender, EmailLayout, IEmailTemplate<T> + templates (de/en), SmtpEmailTransport
  Outbox/              OutboxMessage, OutboxProcessor, OutboxBackgroundService
  Payments/            StripePaymentGateway, StripeOptions, StripeWebhookInbox, StripeEventProcessor, StripeCustomer, Fake/
                       (namespace CoachDili.Infrastructure.Payments – a .Stripe namespace would shadow the SDK)
  Settings/            CachedSettingsProvider (HybridCache)
  Jobs/                PollingBackgroundService (outbox, Stripe inbox), HoldExpiryJob
  DependencyInjection.cs

CoachDili.Api/
  Endpoints/           one folder per feature: ClientsEndpoints.cs, request records + mapping
  Infrastructure/      ProblemDetails mapping, exception handler, antiforgery filter, IEndpointGroup
  Program.cs
```

One use case = one folder containing command/query, handler, validator, DTO(s).

## 3. Naming
| Kind | Pattern |
|---|---|
| Command | `VerbNounCommand` — `CreateClientCommand`, `CancelAppointmentCommand` |
| Query | `GetNounQuery` — `GetClientByIdQuery`, `GetAvailableSlotsQuery` |
| Handler | `<Command/Query>Handler` |
| Validator | `<Command/Query>Validator` |
| DTO | `NounDto`, `NounListItemDto`, `NounDetailsDto` |
| API request | `VerbNounRequest` (Api layer only) — mapped to command via `ToCommand()` |
| Domain event | past tense: `AppointmentBooked`, `ClientArchived` |
| Errors | `NounErrors` static class, codes `"Noun.Reason"` |

## 4. Domain modelling rules
- Entities have **private setters**; state changes only through intention-revealing methods (`appointment.Cancel(by, reason, now)`), which return `Result` when they can fail.
- Factory methods (`Client.Create(...)`) instead of public constructors; a private parameterless constructor for EF.
- Invariants are checked in the domain, **not only** in validators. Validators check input shape (required, length, format); the domain checks business rules.
- Pass time in (`DateTimeOffset now`) and settings values (deadlines, limits) in as parameters. The domain never reads the clock or settings itself.
- Business thresholds come from `ISettingsProvider` ([settings.md](settings.md)), never from constants or `IOptions`.
- Stripe is only reachable through `IPaymentGateway`. Never call external services inside a DB transaction that holds row locks longer than necessary, and never trust webhook payloads without signature verification ([payments.md](payments.md)).
- Collections exposed as `IReadOnlyCollection<T>` backed by a private `List<T>`.
- Value objects as `sealed record` (or `readonly record struct` for IDs implementing `IStronglyTypedId<TSelf>`) with validation in a `Create` method returning `Result<T>`. No `ValueObject` base class — records provide value equality. Keep properties get-only so `with` cannot bypass validation.
- `sealed` by default for classes that are not designed for inheritance.

## 5. EF Core
- Fluent configuration only (no data annotations on domain types), in `Configurations/`.
- Schemas: domain tables in `app` (default schema), Identity + Data Protection keys in `identity`, migrations history in `app.__ef_migrations_history`. All names snake_case.
- Strongly typed IDs via value converters (registered by convention in `ConfigureConventions`).
- `Money` as complex property (`ComplexProperty`), enums stored as strings (`HasConversion<string>()`), max lengths always set.
- Migrations: one per PR at most, descriptive name (`AddClientPackages`). Never edit an applied migration; add a new one. Migrations are applied automatically in Development; in production via the migration bundle `/app/efbundle`, built into the Docker image. Run it before starting a new version, with the connection string in `ConnectionStrings__Database` (see the `migrate` service in `docker-compose.yml`).
- Queries: `AsNoTracking()` + `Select` to DTO; avoid `Include` in queries; avoid N+1. Use `AsSplitQuery()` only when needed.
- Every query that takes user input for a list must be paged or bounded.
- `AppDbContext.SaveChangesAsync` saves, dispatches the domain events of tracked aggregates, and saves changes made by event handlers — all in **one transaction** (a handler exception rolls everything back). Synchronous `SaveChanges` is not allowed for aggregates with pending events.
- Audit fields: entities implement `IAuditable` (private setters); `AuditingInterceptor` fills them from `TimeProvider` and `ICurrentUser`.
- `Persistence/Migrations` is generated code (`generated_code = true` in `.editorconfig`): never edit or reformat it.

## 6. Validation
- FluentValidation validators for every command/query with input. Registered by assembly scanning, executed by `ValidationDecorator`.
- Error messages are **codes**, not prose: `.WithErrorCode("Clients.FirstNameRequired")`. The frontend translates.

## 7. Async & cancellation
- All I/O is async and accepts a `CancellationToken` passed all the way down. No `.Result` / `.Wait()`.

## 8. Style
- File-scoped namespaces, primary constructors for DI in services/handlers, `var` when the type is obvious, collection expressions.
- No regions. Comments only where the *why* is non-obvious.
- Public API of Application/Domain: XML doc comments are not required.
- `dotnet format` must pass (rules come from `/.editorconfig`).

## 9. Handler example

```csharp
internal sealed class CancelAppointmentCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    TimeProvider clock,
    ISettingsProvider settings)
    : ICommandHandler<CancelAppointmentCommand>
{
    public async Task<Result> Handle(CancelAppointmentCommand command, CancellationToken ct)
    {
        var appointment = await db.Appointments
            .SingleOrDefaultAsync(a => a.Id == new AppointmentId(command.AppointmentId), ct);

        if (appointment is null || !currentUser.CanAccessClient(appointment.ClientId))
            return AppointmentErrors.NotFound(command.AppointmentId);

        var s = await settings.GetAsync(ct);

        return appointment.Cancel(
            cancelledBy: currentUser.IsTrainer ? CancelledBy.Trainer : CancelledBy.Client,
            reason: command.Reason,
            now: clock.GetUtcNow(),
            deadline: TimeSpan.FromHours(s.Scheduling.CancellationDeadlineHours));
        // SaveChanges is executed by TransactionDecorator
    }
}
```

## 10. Emails & outbox
- Application code sends an email with `IEmailSender.Enqueue(to, language, model)`. `model` is a record implementing `IEmailModel` (Application, e.g. `PasswordResetEmail(string Email, string Token)`) that holds data only, no text or URLs.
- Infrastructure renders it right away with the matching `IEmailTemplate<TModel>` (registered automatically) in German or English, using `EmailLayout.Compose` (HTML + plain text, all text HTML-encoded). The result is added to `app.outbox_messages` and saved with the next `SaveChangesAsync`, so an email is only sent if the change that caused it is committed.
- `OutboxBackgroundService` runs `OutboxProcessor.ProcessOnceAsync` in a loop. It claims due messages with a lease (`FOR UPDATE SKIP LOCKED`), sends them via SMTP without holding row locks, and retries failures with exponential backoff (`Outbox:*` options). After `Outbox:MaxAttempts` a message is kept unprocessed with `last_error` for inspection. Delivery is at least once.
- Templates build links with `AppOptions.BuildUrl` from `App:BaseUrl` (dev: `http://localhost:5173`).
- Configuration (infrastructure, not practice settings): `App:BaseUrl`, `Email:FromAddress`, `Email:FromName`, `Smtp:Host`, `Smtp:Port` (587), `Smtp:UseSsl` (STARTTLS, default true), `Smtp:UserName`, `Smtp:Password` (secret). Development uses Mailpit (`localhost:1025`, UI on http://localhost:8025).
- Never log recipients or email content; the processor logs message IDs and exception types only.

