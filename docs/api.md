# HTTP API conventions

## 1. General
- REST-ish JSON API under `/api`. Minimal APIs grouped per feature (`MapGroup`), one `IEndpointGroup` class per feature folder, discovered and mapped in `Program.cs`.
- No API versioning for now (single first-party client deployed together with the API). Breaking changes are allowed because frontend and backend ship together; regenerate frontend types in the same PR.
- JSON: `camelCase`, enums as **strings** using the C# member name (`JsonStringEnumConverter`, e.g. `"Active"`), dates as ISO 8601 (`DateTimeOffset` with offset, `DateOnly` as `yyyy-MM-dd`, `TimeOnly` as `HH:mm`).
- Numbers are JSON numbers only (`JsonNumberHandling.Strict`); numeric strings such as `"30"` are rejected. This also keeps the generated frontend types `number` instead of `number | string`.
- Money in JSON: `{ "amount": 120.00, "currency": "CHF" }`.
- IDs are GUID strings.

## 2. Routes

| Prefix | Audience | Example |
|---|---|---|
| `/api/auth` | everyone | `POST /api/auth/login` |
| `/api/trainer` | role Trainer | `GET /api/trainer/clients`, `POST /api/trainer/clients/{id}/archive` |
| `/api/me` | role Client (own data) | `GET /api/me/appointments`, `POST /api/me/appointments` |
| `/api/public` | anonymous (rare) | `GET /api/public/settings` (practice name, languages) |
| `/api/webhooks` | anonymous, **signature-verified** | `POST /api/webhooks/stripe` — no antiforgery, raw body; 200 (also for duplicates), 400 `Payments.WebhookSignatureInvalid` / `Payments.WebhookPayloadInvalid`, 503 if not configured ([payments.md](payments.md) §4) |

Client management (trainer only, details in [domain.md](domain.md) §4.1):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/trainer/clients` | Paged list. `search` (every whitespace-separated term must match first/last name, email or phone, case-insensitive), `status=Active` (default) \| `Archived` \| `All`, `sort=lastName` (default) \| `-lastName` \| `createdAt` \| `-createdAt` |
| POST | `/api/trainer/clients` | Create → 201 `{ id }`. `preferredLanguage` omitted = `Practice.DefaultLanguage`. Duplicate email (case-insensitive, archived included) → 409 `Clients.EmailAlreadyInUse` |
| GET / PUT | `/api/trainer/clients/{id}` | Details incl. `trainerNotes`, `invitationStatus`, `invitedAt` / full update (204). An email change also changes the login email; 409 `Clients.EmailUsedByAnotherAccount` if another login uses it |
| POST | `/api/trainer/clients/{id}/archive`, `/reactivate` | 204; repeating the transition → 409. Archiving blocks the login, reactivating lifts the block |
| POST | `/api/trainer/clients/{id}/invite` | 204; sends (or re-sends) the invitation email. 409 `Clients.Archived`, `Clients.InvitationAlreadyAccepted` or `Clients.EmailUsedByAnotherAccount` (e.g. the trainer's email) |

Products — packages and single sessions (trainer only, details in [domain.md](domain.md) §4.2):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/trainer/packages` | All products (not paged; small catalog), ordered by `sortOrder`, then name. `status=All` (default) \| `Active` \| `Inactive`. `price` is `{ amount, currency }` |
| POST | `/api/trainer/packages` | `{ kind, name, description, sessionCount, sessionDurationMinutes, price, validityDays, isAvailableOnline, sortOrder }` → 201 `{ id }`. `price` is the amount in `Practice.Currency`. New products are active. Name used by another active product (case-insensitive) → 409 `Packages.NameAlreadyInUse` |
| GET / PUT | `/api/trainer/packages/{id}` | Details / full update (204) of the same fields except `kind` (fixed at creation) |
| POST | `/api/trainer/packages/{id}/activate`, `/deactivate` | 204; repeating the transition → 409 (`Packages.AlreadyActive` / `Packages.AlreadyInactive`). Activating → 409 `Packages.NameAlreadyInUse` if another active product has the name |

ClientPackages — products sold to clients (trainer only, details in [domain.md](domain.md) §4.3):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/trainer/clients/{clientId}/packages` | All ClientPackages of the client (not paged), newest sale first, with `usedCredits`, `remainingCredits`, derived `status` and `version` |
| POST | `/api/trainer/clients/{clientId}/packages` | Trainer sale `{ packageId, price?, validFrom? }` → 201 `{ id }` (Location `/api/trainer/client-packages/{id}`). `price` overrides the product price; `validFrom` defaults to today. Inactive product → 422 `Packages.Inactive`; archived client → 409 `Clients.Archived` |
| GET | `/api/trainer/client-packages/{id}` | Details |
| POST | `/api/trainer/client-packages/{id}/extend` | `{ validUntil, version }` → 204. Not later than the current date → 400 `ClientPackages.ValidUntilNotLater`; no expiry → 422 `ClientPackages.NoExpiry`; cancelled → 409 |
| POST | `/api/trainer/client-packages/{id}/cancel` | `{ version }` → 204. Already cancelled → 409; future scheduled appointments → 422 `ClientPackages.HasFutureAppointments` |

Payments — manual payments (trainer only, details in [domain.md](domain.md) §4.5):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/trainer/clients/{clientId}/payments` | Paged list (voided included), newest `paidAt` first |
| POST | `/api/trainer/clients/{clientId}/payments` | `{ amount, method, paidAt, clientPackageId?, note? }` → 201 `{ id }`. `method` must not be `Stripe`. A `clientPackageId` of another client → 404 `ClientPackages.NotFound` |
| POST | `/api/trainer/payments/{id}/void` | `{ reason }` → 204. Already voided → 409; Stripe payment → 422 `Payments.StripePaymentNotVoidable` |

`ClientPackageDto` contains `paidAmount` and `outstandingAmount`; `GET /api/trainer/clients/{id}` contains the client's `outstandingAmount`.

Availability and time off (trainer only, details in [domain.md](domain.md) §4.7):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/trainer/availability` | `{ version, rules: [{ dayOfWeek, startTime, endTime }] }`, sorted Monday first, then by start. Times are `HH:mm` in `Practice.TimeZone` |
| PUT | `/api/trainer/availability` | Full replacement `{ version, rules }` → 200 with the saved rules and their **new** `version`. Errors per rule as `rules[i].startTime` etc. (`Availability.Overlap`, `Availability.EndNotAfterStart`, …); more than 50 rules → `rules: Availability.TooManyRules`; version mismatch → 409 `Common.ConcurrencyConflict` |
| GET | `/api/trainer/availability/windows?from&to` | Concrete availability windows `[{ start, end }]` for the calendar: weekly availability − time off (appointments are **not** subtracted). Same range rules as the slots |
| GET | `/api/trainer/time-off` | Paged, ordered by `start`. Only entries that have not ended yet unless `includePast=true` |
| POST | `/api/trainer/time-off` | `{ start, end, reason? }` → 201 `{ id }`. `end` (exclusive) must be after `start` → 400 `TimeOff.EndNotAfterStart`; `reason` max 200 |
| PUT / DELETE | `/api/trainer/time-off/{id}` | Full update (same body) / delete → 204. Unknown → 404 `TimeOff.NotFound` |
| GET | `/api/trainer/slots?from&to&durationMinutes` | Free slots `[{ start, end }]` from now on (availability − time off − appointments + buffer). Client rules (lead time, horizon) do not apply |

Appointments (trainer only, details in [domain.md](domain.md) §4.6). Every state change sends the `version` it read; a mismatch → 409 `Common.ConcurrencyConflict`:

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/trainer/appointments?from&to&clientId?` | Calendar: appointments that intersect the days (practice time zone, inclusive, max 62 days), ordered by start, with `clientName`, `packageName`, `status`, `version`. Expired payment holds are left out |
| GET | `/api/trainer/appointments/to-review` | Paged: scheduled appointments that have started (to mark completed / no-show), oldest first |
| GET | `/api/trainer/appointments/{id}` | Details |
| POST | `/api/trainer/appointments` | `{ clientId, start, durationMinutes, clientPackageId?, withoutPackage, location?, allowRuleOverride }` → 201 `{ id }`. Credit: the given package, else the default selection (422 `Appointments.NoUsablePackage` if none fits), or none with `withoutPackage`. Outside availability / during time off → 422 `Appointments.OutsideAvailability` / `DuringTimeOff`; too close → 409 `Appointments.BufferConflict` — all three may be overridden with `allowRuleOverride` (UI warning). A real overlap → 409 `Appointments.Overlap` always. Past starts are allowed (bookkeeping) |
| POST | `/api/trainer/appointments/{id}/reschedule` | `{ start, version, allowRuleOverride }` → 204. Only scheduled (409 `Appointments.NotScheduled`); same duration; the package must be valid on the new date (422); same rule checks as create |
| POST | `/api/trainer/appointments/{id}/cancel`, `/late-cancel` | `{ reason?, version }` → 204. Cancel releases the credit; late-cancel keeps it used. Not scheduled → 409 `Appointments.InvalidStatusTransition` |
| POST | `/api/trainer/appointments/{id}/complete`, `/no-show` | `{ version }` → 204. Only after the start (422 `Appointments.NotStartedYet`); completed ↔ no-show can be corrected |

Bookable slots for the signed-in client ([domain.md](domain.md) §4.7, §5):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/me/slots?from&to&clientPackageId` \| `&packageId` | `[{ start, end }]` sorted by start. Exactly one of `clientPackageId` (book with credit: its duration, only days on which it is valid) or `packageId` (book & pay: an active single session sold online). Applies lead time and horizon. `from`/`to` are dates in the practice time zone (inclusive, max 62 days; 400 `Common.Required`, `Slots.DateRangeInvalid`, `Slots.DateRangeTooLong`, `Slots.ProductRequired`). Another client's package → 404; cancelled / no credits left → 409 / 422; product not bookable → 422 `Orders.ProductNotAvailable`; self-booking off → 409 `Appointments.SelfBookingDisabled`; online payments off (with `packageId`) → 409 |

Client self-service (role Client, always scoped to `ICurrentUser.ClientId`):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/me/profile` | `{ firstName, lastName, email, phone, preferredLanguage }` (never trainer notes); 404 `Clients.NotFound` if the login has no client |
| PUT | `/api/me/profile` | `{ phone, preferredLanguage }` → 204. Name and email are changed by the trainer only |
| GET | `/api/me/packages` | Own ClientPackages (not paged, cancelled included), newest sale first: credits, validity, derived `status`, `price`, `paidAmount`, `outstandingAmount`. No `version` |
| GET | `/api/me/appointments?upcoming=true\|false` | Own appointments, paged. `upcoming=true` (default): scheduled and payment holds that have not ended, soonest first; `false`: past and cancelled, newest first. Expired holds are left out. Each has `freeCancellationUntil` (start − `Scheduling.CancellationDeadlineHours`, current setting) |
| POST | `/api/me/appointments` | Book with credit `{ start, clientPackageId? }` → 201 `{ id }` ([domain.md](domain.md) §5). Without `clientPackageId` the soonest-expiring usable package is used (422 `Appointments.NoUsablePackage`). `start` must be an offered slot: 422 `Appointments.InPast` / `TooShortNotice` / `TooFarAhead` / `OutsideAvailability` / `DuringTimeOff` / `NotASlot` / `TooManyOpenBookings`, package rules (`ClientPackages.*`), 409 `Appointments.Overlap` / `BufferConflict` / `SelfBookingDisabled`; another client's package → 404 |
| POST | `/api/me/appointments/{id}/cancel` | `{ reason? }` → 204. Before the deadline → `Cancelled` (credit released), after it → `LateCancelled` (credit used); after the start → 422 `Appointments.AlreadyStarted`. Other clients' appointments → 404 |
| GET | `/api/me/payments` | Own payments, paged, newest `paidAt` first. **Voided payments are not shown** (they are corrections) and the trainer's `note` is never returned |

Payment and settings endpoints (details in [payments.md](payments.md), [settings.md](settings.md)):

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/me/shop` | Products the client can buy online (active + `IsAvailableOnline`), in `sortOrder`. 409 `Orders.OnlinePaymentsDisabled` while online payments are off |
| POST | `/api/me/orders` | `{ packageId }` → 201 `{ orderId, checkoutUrl }` (buy package / single session). 409 online payments off, 422 `Orders.ProductNotAvailable`, 404 `Packages.NotFound`, 503 `Payments.ProviderUnavailable` |
| POST | `/api/me/appointments/checkout` | Book & pay `{ packageId, start }` → 201 `{ orderId, appointmentId, checkoutUrl, holdExpiresAt }` (Location `/api/me/orders/{orderId}`). `packageId` is an active single session sold online (else 422 `Orders.ProductNotAvailable`); `start` must be an offered slot (same rules and errors as `POST /api/me/appointments`). A pending book & pay of the client is cancelled first. Holds the slot (`PendingPayment`) until the order expires; 503 `Payments.ProviderUnavailable` saves nothing |
| GET | `/api/me/orders/{id}` | Order status (polled by the checkout success page): `{ id, purpose, productName, amount, status, createdAt, expiresAt, paidAt, clientPackageId, appointmentId, appointmentStatus }`. For book & pay, `appointmentStatus` is `Scheduled` once confirmed, or `HoldExpired` if the payment came too late for the slot (the credit stays on `clientPackageId`). Other clients' orders → 404 |
| POST | `/api/me/orders/{id}/cancel` | Cancel pending order, release slot hold → 204 (also when already cancelled); 409 `Orders.NotPending` if paid/expired/failed or no longer open at Stripe |
| GET | `/api/trainer/orders` | Online orders, paged, newest first, with client name. Filters `status`, `clientId`, `from`/`to` (order date in the practice time zone, inclusive; `from > to` → 400) |
| GET / PUT | `/api/trainer/settings` | Read / update practice settings (with `version`) |

- Plural nouns for collections, kebab-case for multi-word segments (`/client-packages`).
- State transitions that are not plain updates are **action sub-resources** with `POST`: `/appointments/{id}/cancel`, `/appointments/{id}/complete`, `/payments/{id}/void`, `/clients/{id}/invite`.

## 3. Status codes
| Situation | Code |
|---|---|
| Read OK | 200 |
| Created | 201 + `Location` header + body `{ "id": "…" }` |
| Command OK without body | 204 |
| Accepted (async, e.g. forgot password) | 202 |
| Validation error | 400 ProblemDetails with `errors` |
| Not authenticated | 401 |
| Wrong role | 403 |
| Not found / not yours | 404 |
| Concurrency or uniqueness conflict | 409 |
| Business rule violated | 422 |
| Locked out | 423 |
| Rate limited | 429 |
| External provider (Stripe) unavailable | 503 |

All error responses are `application/problem+json` with extension `code` (e.g. `"Appointments.Overlap"`). The frontend maps `code` → i18n key `errors.<code>`.

- Every problem response carries a `traceId` extension (for support/log correlation).
- Validation errors (400) have `code: "Common.ValidationFailed"` and an `errors` object: keys are **camelCase** property paths (`firstName`, `address.streetName`), values are arrays of error **codes** (`["Clients.FirstNameRequired"]`), never prose.
- Unexpected exceptions return 500 with `code: "Common.Unexpected"` and no internal details.
- Mutating `/api` requests without a valid `X-XSRF-TOKEN` header return 400 with `code: "Common.AntiforgeryTokenInvalid"`.
- Rate-limited requests return 429 with `code: "Common.RateLimited"` and a `Retry-After` header.
- Unknown `/api` routes and missing files return 404 problems; other unknown paths serve the SPA's `index.html` (client-side routing).

## 4. Lists, paging, filtering
- List endpoints return:
  ```json
  { "items": [ … ], "page": 1, "pageSize": 25, "totalCount": 132 }
  ```
- Query parameters: `page` (1-based, default 1), `pageSize` (default 25, max 100), `sort` (`lastName`, `-createdAt`), `search`, plus feature-specific filters (`status=Active`, `from=2026-01-01&to=2026-01-31`).
- Date-range endpoints (calendar) are not paged but require `from`/`to` with a max span of 62 days.

## 5. Optimistic concurrency
Resources with `RowVersion` return it as `version` (uint) in the DTO. Update/transition requests must send it back (`"version": 123`); a mismatch → 409 `Common.ConcurrencyConflict`.

## 6. OpenAPI & frontend types
- `Microsoft.AspNetCore.OpenApi` generates the document at `/openapi/v1.json` (Development only); Scalar UI at `/scalar` (Development only).
- Every endpoint declares `.WithName()`, `.WithTags()`, `.Produces<T>()`/typed results (`Results<Ok<T>, NotFound, ValidationProblem>`) so the document is accurate.
- Frontend types are generated with `openapi-typescript` (`pnpm generate:api`) into `frontend/src/shared/api/schema.d.ts` and used via `openapi-fetch`. Never hand-write request/response types that exist in the schema.

## 7. Endpoint example

```csharp
internal sealed class ClientsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer/clients")
            .WithTags("Clients")
            .RequireAuthorization(Policies.Trainer);

        group.MapPost("/", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                CreateClientRequest request,
                ICommandHandler<CreateClientCommand, Guid> handler,
                CancellationToken ct) =>
            {
                var result = await handler.Handle(request.ToCommand(), ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/clients/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();   // maps Error → ProblemDetails (incl. validation errors)
            })
            .WithName("CreateClient");
    }
}
```
