# Domain

Business domain of CoachDili. **This is the source of truth for business rules.** If code and this document disagree, raise it in the PR.

Rules marked **(default)** are assumptions the product owner has not confirmed yet. Implement them, but keep them easy to change. See [Open questions](#8-open-questions).
Values written as `Setting.Name` are **practice settings stored in the database** and editable by the trainer in the admin UI (see [settings.md](settings.md)). Never hard-code them.

## 1. Context

- One **practice** with one **trainer**. This is not multi-tenant. Do not add `TrainerId`/`TenantId` columns unless an ADR introduces multi-trainer support.
- The trainer works with **clients** in 1:1 sessions (personal training).
- The trainer sells **products**: **packages** of several sessions (e.g. "10 × 60 min") and **single sessions** (e.g. "1 × 60 min"). Every purchase gives the client **credits**; each attended or late-cancelled session uses one credit.
- Clients can buy products **online with Stripe** (Stripe Checkout). The trainer can also sell products directly and **record manual payments** (cash, bank transfer, TWINT on site, card terminal). Details: [payments.md](payments.md).

## 2. Roles

| Role | Description |
|---|---|
| `Trainer` | Full access to all data and settings. Seeded on first start from configuration. |
| `Client` | Access to **own** profile, appointments, credits, orders and payments only. Can buy products, and book/cancel own appointments within the rules below. |

## 3. Ubiquitous language (EN ↔ DE)

| Code term (EN) | UI term (DE) | Meaning |
|---|---|---|
| Client | Kunde / Kundin | Person training with the trainer; may have a login |
| Invitation | Einladung | Email link that lets a client set a password and activate their account |
| Product | Angebot | Something the trainer sells: a package or a single session |
| Package | Abo / Paket | Product with several sessions, e.g. "10er-Abo 60 min" |
| Single session | Einzeltraining | Product with exactly one session, e.g. "Einzeltraining 60 min" |
| ClientPackage | Guthaben / Abo des Kunden | A product bought by a specific client, with credits and validity (also for single sessions) |
| Credit | Einheit | One session included in a ClientPackage |
| Order | Bestellung | An online purchase by a client, paid through Stripe Checkout |
| Payment | Zahlung | Money received from a client (via Stripe or recorded manually by the trainer) |
| Outstanding amount | Offener Betrag | Price of a ClientPackage minus its payments |
| Appointment | Termin | A scheduled 1:1 session |
| Slot hold | Reservation | Slot blocked for a short time while the client pays a single session |
| Availability | Verfügbarkeit | Weekly time windows in which clients may book |
| Time off | Abwesenheit | Period in which the trainer is unavailable (overrides availability) |
| Late cancellation | Kurzfristige Absage | Client cancels after the cancellation deadline; the credit is used |
| No-show | Nicht erschienen | Client did not attend; the credit is used |
| Practice settings | Einstellungen | Trainer-editable configuration stored in the database |

## 4. Aggregates

### 4.1 Client
| Field | Notes |
|---|---|
| `Id` | `ClientId` |
| `FirstName`, `LastName` | required, max 100 |
| `Email` | required, unique (case-insensitive), max 256 |
| `Phone` | optional, max 32. E.164 preferred; common formats (`079 123 45 67`) are accepted: optional leading `+`, then digits, spaces, `()-/`, 5–15 digits |
| `DateOfBirth` | optional `DateOnly`, between 1900-01-01 and today |
| `PreferredLanguage` | `de` \| `en`, default `Practice.DefaultLanguage`. Used for emails and Stripe Checkout locale. |
| `TrainerNotes` | optional, max 4000. **Sensitive** (may contain health info). Trainer-only, never returned to clients, never logged, never sent to Stripe. |
| `UserId` | nullable link to the Identity user, set when the client is first invited |
| `InvitationStatus` | `NotInvited`, `Pending` (invitation sent, no password yet), `Accepted` (can log in). `InvitedAt` = time of the latest invitation |
| `Status` | `Active`, `Archived` |

Rules:
- Email must be unique among all clients (archived included).
- Archived clients cannot log in, buy or book, and are hidden from default lists. Archiving cancels all **future** appointments (releasing their credits) and expires open orders.
- A client can be reactivated.
- Changing a client's email also changes the login email (via `IIdentityService`). **(default)** No reconfirmation of the new address: the trainer enters it and is trusted; the confirmation state of the login is kept.
- The trainer can (re-)invite a client unless the client is archived or has already accepted. Re-inviting invalidates older links. Archiving blocks the login (existing sessions end within the security stamp interval); reactivating lifts the block. A password reset does not lift it.

### 4.2 Product (`Package` aggregate)
One aggregate for packages and single sessions, distinguished by `Kind`.

| Field | Notes |
|---|---|
| `Kind` | `Package` \| `SingleSession`. Fixed at creation |
| `Name` | required, max 100, unique (case-insensitive) among active products. Activating a product whose name is now used by another active product is rejected |
| `Description` | optional, max 1000, shown in the client shop. **(later)** translated per language |
| `SessionCount` | `SingleSession`: always 1. `Package`: 2–100 |
| `SessionDurationMinutes` | 15–240, multiple of 15 |
| `Price` | `Money` in `Practice.Currency`, > 0, max 999,999.99 (Stripe Checkout limit), at most two decimal places |
| `ValidityDays` | optional, 1–3650; null = no expiry. **(default)** UI suggests 180 for packages and 90 for single sessions |
| `IsActive` | new products are active. Inactive products cannot be sold; existing ClientPackages are unaffected. Products are deactivated, never deleted |
| `IsAvailableOnline` | if true, clients can buy it themselves through Stripe. If false, only the trainer can sell it |
| `SortOrder` | 0–9999, display order in the shop and product list (ascending, then by name) |

### 4.3 ClientPackage
Created when a product is **sold** to a client. There are two ways:
- **Trainer sale**: the trainer sells the product directly. Payment is recorded manually now or later, so the ClientPackage can have an outstanding amount.
- **Online purchase**: created automatically when Stripe confirms the payment of an [Order](#44-order). It is fully paid.

It copies (snapshots) `Kind`, `Name`, `SessionCount`, `SessionDurationMinutes` and `Price` from the product, so later product changes do not affect it.

| Field | Notes |
|---|---|
| `ClientId`, `PackageId` | |
| snapshot fields | see above. For trainer sales, `Price` may be overridden (discount). **(default)** The override may be 0 (free of charge), max 999,999.99 |
| `Source` | `TrainerSale` \| `OnlinePurchase` |
| `OrderId` | set when `Source = OnlinePurchase` |
| `SoldAt` | |
| `ValidFrom`, `ValidUntil` | Calendar dates (`DateOnly`) in `Practice.TimeZone`, both **inclusive**. `ValidFrom` defaults to today (the trainer may choose another date, also in the past or future). `ValidUntil = ValidFrom + ValidityDays` or null (never expires) |
| `UsedCredits` | stored counter, see rules |
| `CancelledAt` | set when cancelled |
| `Version` | `xmin` concurrency token |
| `Status` | derived, first match wins: `Cancelled`, `Exhausted` (no credits left), `Expired` (`ValidUntil` < today), else `Active` |

Rules:
- `UsedCredits` = number of linked appointments with status `Scheduled`, `Completed`, `LateCancelled` or `NoShow`. Scheduled appointments **reserve** a credit. It is **stored** on the ClientPackage and changed only by appointment transitions (reserve/release), so the `xmin` row version prevents two bookings from spending the same last credit.
- `RemainingCredits = SessionCount − UsedCredits`, never negative.
- `OutstandingAmount = Price − Sum(non-voided payments − refunds)` over the payments linked to the ClientPackage. Overpayment is allowed (negative amount) but shown as a warning.
- **(default)** The outstanding amount of a **client** is the sum of the outstanding amounts of their ClientPackages that are **not cancelled**. Payments not linked to a ClientPackage do not reduce it.
- A ClientPackage can only be used for appointments whose **start** is within `[ValidFrom, ValidUntil]` and whose duration equals `SessionDurationMinutes`.
- The trainer may **extend** `ValidUntil` or **cancel** a ClientPackage. Cancelling is only allowed if it has no future scheduled appointments; a cancelled ClientPackage can no longer be used or extended. Extending requires a date later than the current `ValidUntil` (it may re-open an expired package); a ClientPackage without expiry cannot be extended.
- Only **active** products can be sold, and not to **archived** clients.
- **(default)** A client may hold several active ClientPackages. Credits are used **soonest-expiring first**: packages with an expiry date first, ordered by `ValidUntil`; then packages without expiry, oldest `SoldAt` first (ties: oldest `SoldAt`). Only packages that can cover the appointment (not cancelled, credit left, valid on the start date, matching duration) are considered. The client may also choose a specific one when booking.
- **Refund policy:** when an appointment is cancelled in time (by the client before the deadline, or by the trainer at any time), the credit goes back to the ClientPackage. **No money is refunded automatically**, and this also applies to single sessions. The client rebooks within the validity, and the trainer can extend the validity if needed. Money refunds are an exception and are done by the trainer in the Stripe Dashboard (see [payments.md](payments.md) §6).

### 4.4 Order
An online purchase by a client. Represents one Stripe Checkout Session.

| Field | Notes |
|---|---|
| `ClientId`, `PackageId` | the product must be active and `IsAvailableOnline` |
| `Amount` | `Money`, snapshot of the product price at order time |
| product snapshot | `Kind`, `ProductName`, `SessionCount`, `SessionDurationMinutes`, `ValidityDays` at order time; the ClientPackage is created from it |
| `Purpose` | `BuyProduct` (package or single session to use later) \| `BookAndPay` (single session for a specific slot) |
| `AppointmentId` | set when `Purpose = BookAndPay`; points to the appointment holding the slot (created as `PendingPayment`, `HoldExpiresAt = ExpiresAt`). One order per appointment |
| `Status` | `Pending`, `Paid`, `Expired`, `Cancelled`, `Failed` |
| `ExpiresAt` | `now + Payments.CheckoutTimeoutMinutes` (Stripe allows 30 min – 24 h) |
| `StripeCheckoutSessionId`, `StripePaymentIntentId` | external references (Infrastructure only, opaque strings in the domain) |
| `PaidAt` | |

Status transitions:
```
Pending ──► Paid       (Stripe webhook confirms payment) → creates ClientPackage + Payment; BookAndPay: confirms appointment
Pending ──► Expired    (Stripe session expired / ExpiresAt passed) → BookAndPay: releases slot hold
Pending ──► Cancelled  (client returns via "cancel" URL or cancels in app) → expires the Stripe session; releases slot hold
Pending ──► Failed     (async payment failed)
Expired / Cancelled / Failed ──► Paid   (late payment confirmed by Stripe, see rules)
```
Rules:
- Fulfilment is **idempotent**: the same Stripe event processed twice must not create two ClientPackages. An already `Paid` order is left unchanged; the database allows only one ClientPackage and one Payment per order.
- Payment is accepted only if the confirmed amount **and currency** equal the order's `Amount`; otherwise the order stays as it is (`Orders.AmountMismatch`).
- **(default)** A payment confirmed by Stripe after the order expired, was cancelled or failed is still fulfilled (the money has arrived). Later expiry/failure events for a `Paid` order change nothing.
- The ClientPackage of an online purchase is valid from the **payment date** (practice time zone); `ValidUntil = payment date + ValidityDays`.
- Cancelling an already cancelled order succeeds (idempotent); other non-pending orders cannot be cancelled.
- A client may have at most one `Pending` `BookAndPay` order at a time. Starting a new one cancels the previous one.
- **Late payment edge case:** payment succeeds although the hold has already been released, and the slot is now taken. The order still becomes `Paid` and the ClientPackage (1 credit) is created, but no appointment is confirmed. Client and trainer are notified so the client can rebook. If the slot is still free, the appointment is confirmed normally.

### 4.5 Payment
| Field | Notes |
|---|---|
| `ClientId` | required |
| `ClientPackageId` | optional. A manual payment can also be unrelated to a package. Must belong to the same client |
| `OrderId` | set for Stripe payments |
| `Amount` | `Money`, > 0, max 999,999.99, in `Practice.Currency` |
| `Method` | `Stripe`, `Cash`, `BankTransfer`, `Twint`, `Card`, `Other` (`Twint`/`Card` = paid on site, outside Stripe) |
| `PaidAt` | date of payment (`DateOnly`, practice time zone), not in the future and not before 2000-01-01 (typo guard) |
| `RefundedAmount` | `Money`, default 0. Only for Stripe payments, updated from Stripe refund webhooks |
| `Note` | optional, max 500 |

Rules:
- Payments are **immutable** once recorded. Corrections to manual payments are made by **voiding** them (`IsVoided`, `VoidReason`, `VoidedAt`) and recording a new payment. **(default)** A void reason is required (max 500). Voided payments do not count towards sums.
- `Stripe` payments are created **only** by webhook fulfilment and cannot be voided in the app. Refunds happen in Stripe and are mirrored via `RefundedAmount`.
- Clients see their own payments read-only. **(default)** Voided payments and payment notes are not shown to clients.

### 4.6 Appointment
| Field | Notes |
|---|---|
| `ClientId` | required |
| `ClientPackageId` | nullable. Null means "not covered by a package" (trainer-created only) or "pending payment" |
| `Start`, `End` | `DateTimeOffset`; `End > Start`. The duration follows the product rules: 15–240 minutes, multiple of 15 |
| `Status` | `PendingPayment`, `Scheduled`, `Completed`, `Cancelled`, `LateCancelled`, `NoShow`, `HoldExpired` |
| `HoldExpiresAt` | required for `PendingPayment`; kept after the hold expired, cleared when the payment is confirmed |
| `BookedBy` | `Trainer` \| `Client` |
| `CancelledAt`, `CancelledBy` | set when cancelled (`Trainer` \| `Client`) |
| `CancellationReason` | optional, max 500 |
| `Location` | optional free text, max 200 |
| `RowVersion` | `xmin` concurrency token |

Status transitions:
```
PendingPayment ──► Scheduled     (order paid; credit of the new single-session ClientPackage is assigned)
PendingPayment ──► HoldExpired   (order expired/cancelled, or HoldExpiresAt passed)
Scheduled ──► Completed          (trainer; only after Start)
Scheduled ──► NoShow             (trainer; only after Start)
Scheduled ──► Cancelled          (trainer any time; client before deadline) → credit released
Scheduled ──► LateCancelled      (client after deadline, or trainer explicitly) → credit used
```
All other transitions are invalid. The trainer may correct `Completed` ↔ `NoShow`. `HoldExpired` ──► `Scheduled` is the late payment case (§4.4): allowed only if the slot is still free.

Rules:
- **No overlaps:** appointments in status `PendingPayment` (with an unexpired hold) or `Scheduled` must not overlap. This includes a buffer of `Scheduling.BufferMinutes` (default 15) between them. A real overlap → `Appointments.Overlap`; only too close → `Appointments.BufferConflict`. The database backs the overlap part (not the buffer, which is a setting) with an exclusion constraint, so two concurrent bookings cannot both win; payment holds whose expiry has passed are ended (`HoldExpired`) when their slot is booked.
- Clients always book with a credit (or through book & pay). The trainer may create appointments **not covered** by a package.
- A client can cancel only before `Start`; the trainer can cancel at any time (credit released). Completed / no-show can only be recorded once the appointment has started.
- Clients cannot create appointments in the past. The trainer may create past appointments for bookkeeping. They start as `Scheduled` and can then be marked `Completed`.
- **Cancellation deadline:** `Scheduling.CancellationDeadlineHours` (default 24) before `Start`.
- Unattended `Scheduled` appointments are **not** completed automatically. The trainer gets a "to review" list of past `Scheduled` appointments.

### 4.7 Availability & TimeOff
- `AvailabilityRule`: `DayOfWeek`, `StartTime` (`TimeOnly`, whole minutes), `EndTime` (exclusive, after `StartTime` on the same day), in `Practice.TimeZone`. A day can have several rules, but they must not overlap (touching windows such as 08:00–12:00 and 12:00–13:00 are fine).
- All rules form one `WeeklyAvailability` aggregate (a single row, like the practice settings, at most 50 rules). The trainer always replaces the whole week, with optimistic concurrency. It starts empty: nobody can book until the trainer adds rules.
- `TimeOff`: `Start`, `End` (exclusive, after `Start`), optional `Reason` (trainer-only, max 200). Time off may overlap other time off. The UI enters it in the practice time zone; without times it covers whole days (start of the first to the end of the last day).
- Bookable slots are computed, not stored: availability − time off − blocking appointments (+ buffer). Slots are aligned to `Scheduling.SlotGranularityMinutes` (default 30) and use the session duration of the selected ClientPackage or single-session product.
  - **(default)** The grid starts at the beginning of each availability window (a window from 08:15 offers 08:15, 08:45, …), and a slot must end within its window.
  - Daylight saving time: on the day clocks go forward, start times that do not exist (02:00–02:59 in Zurich) are skipped; on the day they go back, repeated start times are offered once (the later occurrence). Durations are real elapsed time.
  - Time off blocks slots without buffer; appointments block their time plus the buffer on both sides. Expired payment holds do not block.

## 5. Client self-booking rules
There are two ways to book:
- **Book with credit:** the client picks one of their ClientPackages (or the default selection from §4.3) and a slot → the appointment is `Scheduled` immediately.
- **Book and pay:** the client picks a single-session product and a slot. The appointment is created as `PendingPayment`, which holds the slot for `Payments.CheckoutTimeoutMinutes` (default 30, minimum 30 because of Stripe). An Order (`BookAndPay`) is created and the client is redirected to Stripe Checkout. When payment succeeds, the appointment becomes `Scheduled`.

The client may book a slot only if all of the following hold:
1. The client is `Active` and has a confirmed login.
2. The slot lies fully within availability, is not in time off, and does not overlap blocking appointments (+ buffer).
3. `Start ≥ now + Scheduling.MinBookingLeadTimeHours` (default 24).
4. `Start ≤ now + Scheduling.MaxBookingHorizonDays` (default 56).
5. *Book with credit:* the client has a ClientPackage that is valid at `Start`, has `RemainingCredits ≥ 1` and a matching duration. *Book and pay:* the product is a `SingleSession` that is active and `IsAvailableOnline`.
6. At most `Scheduling.MaxOpenBookingsPerClient` (default 4) future `Scheduled` + `PendingPayment` appointments.

A client books one of the offered slots (`GET /api/me/slots`): the start must also lie on the slot grid (§4.7). **(default)** Without an explicit choice, the credit comes from the soonest-expiring usable package (§4.3), whatever its session duration.

The trainer may override rules 2–6 (with a UI warning), but never rule 1 for client-facing features. A real overlap with another blocking appointment can never be overridden (§4.6). The trainer may also reschedule a scheduled appointment (same duration; its package must be valid on the new date).
Rules 2–6 are checked again when a `PendingPayment` appointment is confirmed. Only rule 2 can fail at that point (see the late payment edge case in §4.4).

## 6. Settings
All thresholds above, plus the practice name, time zone, currency and default language, are **practice settings** in the database. The trainer edits them in the admin UI. Changes apply to **future actions only**: existing appointments, orders and ClientPackages are not re-evaluated. Full list and validation ranges: [settings.md](settings.md).

## 7. Notifications (emails)
Sent in the client's `PreferredLanguage` via the outbox:
- Invitation (link valid 7 days)
- Password reset
- Appointment booked / cancelled (in time: credit back; late: credit used; by the trainer: with the reason). Sent to the client; when the client booked or cancelled, also sent to the trainer if `Notifications.NotifyTrainerOnClientBooking` is on. Book & pay sends the booking email once the payment is confirmed. **(default)** No emails for appointments that have already started (trainer bookkeeping) or for archived clients (archiving cancels their appointments silently).
- Purchase confirmation (online order paid; not for book & pay, which gets the booking email). Stripe's own receipt email is optional and is configured in the Stripe Dashboard.
- Late payment edge case (§4.4), sent to client and trainer
- Trainer emails go to `Practice.ContactEmail` (none if it is empty) in `Practice.DefaultLanguage`.
- **(later)** Reminder `Notifications.ReminderHoursBefore` hours before the appointment
- **(later)** Package almost used up (1 credit left) / about to expire (14 days)

## 8. Open questions
Answer these with the product owner, then update this doc and remove the **(default)** marker.

1. When a deadline setting changes, should existing bookings keep the rule from booking time (snapshot)? Currently: **no**, the current setting applies.
2. Should clients be able to request appointments outside availability (trainer approves)? Currently: **no**.
3. Several active packages per client: allowed? Currently: **yes**.
4. Are invoices/receipts (PDF, Swiss QR-bill) needed beyond Stripe receipts? Currently: **not in MVP**.
5. Group sessions? Currently: **no**, 1:1 only.
6. VAT handling on prices? Currently: prices are gross, no VAT logic, no Stripe Tax.
7. Multiple trainers / locations in the future? This affects the data model (ADR needed).
8. Should money refunds be possible from the admin UI (Stripe Refund API)? Currently: **no**, they are done in the Stripe Dashboard.
9. Should clients be able to pay an outstanding amount of a trainer sale online? Currently: **no**.
