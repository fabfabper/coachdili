# Practice settings (database configuration)

Decision: [ADR-0010](adr/0010-settings-in-database.md).

## 1. Rule: database or configuration?
| Goes into the **database** (trainer edits in admin UI) | Stays in **configuration** (appsettings / env / secrets) |
|---|---|
| Business rules and thresholds (deadlines, lead times, buffers, limits) | Secrets: DB connection string, Stripe keys, SMTP credentials, seed trainer password |
| Practice data (name, contact email, time zone, currency, default language) | Infrastructure: URLs, ports, logging, OpenTelemetry, Data Protection |
| Notification preferences | Anything needed **before** the database is reachable |

If a value changes business behaviour and the trainer could reasonably want to change it, it is a **setting**. Never hard-code such values, and never read them from `IOptions`.

## 2. Model
- `PracticeSettings` is a **single-row aggregate** in Domain (`Settings/`) with grouped value objects. It has typed properties, not a key/value table, which gives type safety, validation and simple EF mapping.
- `Version` (PostgreSQL `xmin`) handles optimistic concurrency.
- Groups are value objects (`PracticeInfo`, `SchedulingSettings`, `PaymentSettings`, `NotificationSettings`) whose `Create` methods check the ranges below and return per-field error codes (`practice.name`, `scheduling.bufferMinutes`, …). They are mapped as EF complex properties into one table `app.practice_settings`.
- The row (fixed ID `PracticeSettingsId.Singleton`) is created on startup by `SettingsSeeder` (which also creates the empty weekly availability row, see [domain.md](domain.md) §4.7) with the defaults below, so `Practice.ContactEmail` can come from `Seed:TrainerEmail`. Adding a new setting = add a property + its default (in the value object's `Default`, and a migration default for the existing row) + an admin UI field + i18n keys.
- Changes are audited (`ModifiedAt/By`). **(later)** History table.

## 3. Settings

| Setting | Type | Default | Validation |
|---|---|---|---|
| `Practice.Name` | string | "CoachDili" | 1–100 chars |
| `Practice.ContactEmail` | email | from seed config (`Seed:TrainerEmail`), else empty | valid email, or empty |
| `Practice.TimeZone` | IANA tz id | `Europe/Zurich` | must exist in `TimeZoneInfo` |
| `Practice.Currency` | ISO 4217 | `CHF` | one of `CHF`, `EUR`, `USD`, `GBP` (all supported by Stripe); **read-only once any product, order or payment exists** (`ICurrencyUsage`; checks products and payments — orders are added with M3-6) |
| `Practice.DefaultLanguage` | `de`\|`en` | `de` | used for emails when the recipient's language is unknown |
| `Scheduling.CancellationDeadlineHours` | int | 24 | 0–168 |
| `Scheduling.MinBookingLeadTimeHours` | int | 24 | 0–168 |
| `Scheduling.MaxBookingHorizonDays` | int | 56 | 1–365 |
| `Scheduling.BufferMinutes` | int | 15 | 0–120, multiple of 5 |
| `Scheduling.SlotGranularityMinutes` | int | 30 | one of 15, 30, 60 |
| `Scheduling.MaxOpenBookingsPerClient` | int | 4 | 1–50 |
| `Scheduling.ClientSelfBookingEnabled` | bool | true | if false, only the trainer books |
| `Payments.OnlinePaymentsEnabled` | bool | true | if false, the shop and book-and-pay are hidden and return 409 |
| `Payments.CheckoutTimeoutMinutes` | int | 30 | 30–120 (Stripe minimum is 30) |
| `Notifications.NotifyTrainerOnClientBooking` | bool | true | |
| `Notifications.ReminderHoursBefore` | int? | null (off) | 1–72, **(later)** |

## 4. Access in code
- Application port: `ISettingsProvider` with `Task<PracticeSettingsDto> GetAsync(CancellationToken ct)`, returning an immutable snapshot.
- Infrastructure implementation (`CachedSettingsProvider`): reads from the DB and caches with `HybridCache` (in-memory; one app instance) for at most 5 minutes. The cache is invalidated by the `PracticeSettingsChanged` domain event handler. That handler runs just before the transaction commits, so a read racing with a save can re-cache the old values; the 5-minute expiration bounds this. If multiple instances are ever deployed, a distributed cache or short expiration is needed (ADR).
- Handlers call `ISettingsProvider` and pass values into domain methods, e.g. `appointment.Cancel(by, reason, now, deadline: TimeSpan.FromHours(s.Scheduling.CancellationDeadlineHours))`. The domain **never** reads settings itself.
- Tests: build update requests with `PracticeSettingsRequestBuilder` (integration tests). Never rely on implicit defaults in assertions. The settings row is re-seeded with the defaults (and the cache cleared) after every database reset.

## 5. API & UI
- `GET /api/trainer/settings` → `{ version, currencyLocked, practice: {…}, scheduling: {…}, payments: {…}, notifications: {…} }`. Languages are `de`/`en`.
- `PUT /api/trainer/settings` → full replacement `{ version, practice, scheduling, payments, notifications }`; 200 with the saved settings and their **new** `version`. Validation errors per field (400, keys like `scheduling.bufferMinutes`, codes `Settings.*`; a changed currency while locked → `practice.currency: Settings.CurrencyLocked`); version mismatch → 409 `Common.ConcurrencyConflict`.
- `GET /api/public/settings` (anonymous) → `{ practiceName, defaultLanguage, timeZone, currency, onlinePaymentsEnabled, clientSelfBookingEnabled, cancellationDeadlineHours, checkoutTimeoutMinutes }` (the last two for client help texts). Served from the cache.
- Admin UI: `/trainer/settings`, grouped sections (Practice, Scheduling, Payments, Notifications). Every field has a help text explaining its effect (i18n de + en). After saving, a notice reminds the trainer that changes apply to future bookings only.
