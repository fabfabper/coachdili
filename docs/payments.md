# Payments (Stripe)

Decision: [ADR-0009](adr/0009-stripe-checkout.md). Business rules: [domain.md](domain.md) §4.3–4.6 and §5.

## 1. Overview
- Online payments use **Stripe Checkout** (hosted payment page, redirect). Card data never touches our servers or frontend (PCI SAQ A). No Stripe.js or Payment Element is needed.
- Payment methods are configured in the **Stripe Dashboard**: cards, Apple Pay / Google Pay, TWINT. **Only enable instant payment methods.** Delayed methods (e.g. bank debits) break the slot hold of book-and-pay. If such methods are ever enabled, they must be restricted to `BuyProduct` orders.
- Manual payments (cash, bank transfer, on-site TWINT/card) are still recorded by the trainer. Stripe is not involved for those.
- Currency = `Practice.Currency` (default CHF). Stripe amounts are in **minor units** (`long`, e.g. CHF 120.00 → `12000`). Convert only in Infrastructure.

## 2. Architecture
```
Application                              Infrastructure (Payments/, namespace CoachDili.Infrastructure.Payments)
  Abstractions/Payments/
    IPaymentGateway  ◄──────────────────  StripePaymentGateway (Stripe.net) | Fake/FakePaymentGateway
      CreateCheckoutSessionAsync(request) → { SessionId, Url }   (request = order id, customer, product name, amount, language, expiresAt)
      ExpireCheckoutSessionAsync(sessionId)
    PaymentEvent records  ◄─────────────  StripeEventMapper (Stripe event → CheckoutSessionPaid / …Expired / …PaymentFailed / ChargeRefunded)
  Orders/…  commands & handlers           StripeWebhookInbox (signature check → stripe_events)
  Payments/HandlePaymentEvent/  ◄───────  StripeEventProcessor + StripeInboxBackgroundService
                                          StripeOptions (SecretKey, WebhookSecret, …) – secrets, NOT in DB
                                          stripe_customers table (ClientId ↔ cus_…)
Api: StripeWebhookEndpoints (POST /api/webhooks/stripe), DevFakeCheckoutEndpoints (/dev/fake-checkout, fake gateway only)
```
- Only Infrastructure references `Stripe.net`. Domain and Application know only opaque string IDs. Amounts are converted to minor units only in `StripeAmounts` (CHF/EUR/USD/GBP, two decimals).
- The gateway never throws for provider problems: Stripe errors, network failures and a missing `Stripe:SecretKey` → `Payments.ProviderUnavailable` (503); expiring a session that is no longer open → `Payments.CheckoutSessionNotOpen` (409). Stripe error details are logged without personal data.
- A Stripe Customer is created lazily per client on the first checkout and stored in `stripe_customers` (idempotency key `customer-{clientId}`; the mapping is saved immediately, not with the caller's unit of work). Only these fields are sent to Stripe: email, full name, and `metadata.clientId`. **Never** send trainer notes or other personal data. **(later)** Email/name changes are not synced to existing Stripe customers.

## 3. Checkout flow (`BuyProduct` and `BookAndPay`)
1. The client calls `POST /api/me/orders` (buy product) or `POST /api/me/appointments/checkout` (book and pay).
2. The handler validates the rules (`Payments.OnlinePaymentsEnabled` → else 409 `Orders.OnlinePaymentsDisabled`; product active and online → else 422 `Orders.ProductNotAvailable`) and builds the `Order` (`Pending`, `ExpiresAt`, product snapshot). For book-and-pay it also creates an `Appointment` (`PendingPayment`, `HoldExpiresAt = ExpiresAt`).
3. `IPaymentGateway.CreateCheckoutSession` is called with these parameters:
   - `mode=payment`, one line item built from the order snapshot (`price_data`, product name, quantity 1)
   - `client_reference_id = orderId`, `metadata.orderId`, `metadata.clientId`
   - `customer = cus_…`, `locale` = client language
   - `expires_at = order.ExpiresAt`, but at least now + 31 min (Stripe requires ≥ 30 min when the request arrives; a session outliving its order is harmless because late payments are fulfilled)
   - `success_url = {App:BaseUrl}/checkout/success?orderId={orderId}`
   - `cancel_url = {App:BaseUrl}/checkout/cancelled?orderId={orderId}`
   - **Idempotency key** = `checkout-{orderId}`
4. The order (with `StripeCheckoutSessionId`, and the hold for book-and-pay) is saved in **one transaction** and the API returns `201 { orderId, checkoutUrl }`. The frontend sets `window.location.href = checkoutUrl`.
5. The client pays on Stripe and is redirected to `success_url`. The success page **does not trust the redirect**: it polls `GET /api/me/orders/{id}` until the status is `Paid` (or shows "processing" after ~30 s).
6. Stripe sends the webhook → fulfilment (§4).
7. `cancel_url` → the frontend calls `POST /api/me/orders/{id}/cancel` → `ExpireCheckoutSession` → order `Cancelled`, and the slot hold is released. If the session is no longer open at Stripe (just paid or expired), the order stays as it is and the call returns 409 `Orders.NotPending`; the webhook then updates the order.

If creating the Stripe session fails, the handler returns `Payments.ProviderUnavailable` (503) and **nothing is saved** (no order, no hold), which has the same effect as a failed order with a released hold.

## 4. Webhooks
- Endpoint: `POST /api/webhooks/stripe`. It is anonymous, **excluded from antiforgery**, and not rate-limited per IP.
- It reads the **raw body** and verifies the signature with `EventUtility.ValidateSignature(json, header["Stripe-Signature"], WebhookSecret, tolerance)` (tolerance `Stripe:WebhookTolerance`, default 5 min). Missing/invalid/too old signature → 400 `Payments.WebhookSignatureInvalid`; signed but not a Stripe event → 400 `Payments.WebhookPayloadInvalid`; `Stripe:WebhookSecret` not configured → 503 `Payments.ProviderUnavailable` (Stripe retries).
- **Inbox pattern:** the endpoint stores the event (`stripe_events`: event id **unique**, type, payload, received at) and returns 200 immediately. Duplicate event ids are ignored, which makes processing idempotent. A background processor (`StripeEventProcessor`, same lease/`SKIP LOCKED` claiming and tuning as the email outbox, `Outbox:*`) handles stored events in received order through `HandlePaymentEventCommand`, each in its own scope/transaction:
  - events that require no action (other types, a completed session that is not paid yet) → marked processed;
  - handler success → `processed_at`;
  - handler returns a failure (e.g. amount mismatch) or the payload is unparseable → `failed_at` + `last_error`, **not retried** (kept for inspection);
  - handler throws (e.g. database down) → retried with exponential backoff up to `Outbox:MaxAttempts`.
- Events handled:

| Event | Action |
|---|---|
| `checkout.session.completed` | If `payment_status = paid` → `FulfillOrder` |
| `checkout.session.async_payment_succeeded` | `FulfillOrder` |
| `checkout.session.async_payment_failed` | Order `Failed`, release hold |
| `checkout.session.expired` | Order `Expired`, release hold |
| `charge.refunded` | Update `Payment.RefundedAmount` |

- `FulfillOrder` runs in one transaction. It does the following:
  - sets the order to `Paid`
  - creates a ClientPackage (`Source = OnlinePurchase`)
  - creates a Payment (`Method = Stripe`, `StripePaymentIntentId`)
  - for book-and-pay: assigns the credit and sets the appointment to `Scheduled`. If the hold has already ended, it is confirmed only if the slot is still free (overlap + buffer) and the client is active; otherwise the late-payment edge case applies (the order is `Paid`, the client keeps the 1-credit package). If a concurrent booking wins the database overlap constraint, the event is retried and then takes the late-payment path
  - raises domain events (emails)
- Always re-read the order from our DB (by `client_reference_id`/`metadata.orderId`, else by session id). Amount and product come from the **order snapshot**, never from webhook metadata alone. Verify that `amount_total` and `currency` match the order. On a mismatch the order is unchanged, the event is marked failed (`Orders.AmountMismatch`) and the trainer is alerted.
- **Trainer alert:** whenever an event is marked failed (amount mismatch, unknown order/payment, unparseable), an email (`PaymentEventFailedEmail`, de/en in `Practice.DefaultLanguage`) goes to `Practice.ContactEmail` (skipped if empty).
- Idempotency: an already `Paid` order is a no-op; unique indexes on `client_packages.order_id` and `payments.order_id` stop a second fulfilment. If two events for the same order are processed concurrently, the loser gets a concurrency conflict (or unique violation) and is **retried**, never marked failed.
- The client receives a purchase confirmation email (`OrderPaid` domain event → outbox) with a link to `/client/packages`.
- `charge.refunded` sets `Payment.RefundedAmount` to Stripe's running total (`amount_refunded`; smaller totals from out-of-order events are ignored). The ClientPackage's outstanding amount grows accordingly.

## 5. Hold expiry safety net
A background job (`HoldExpiryJob` via `ExpireHoldsCommand`) runs every minute. It expires `Pending` orders whose `ExpiresAt` has passed (releasing the hold of a book-and-pay order) and `PendingPayment` appointments whose `HoldExpiresAt` has passed, in batches of 100. This covers lost or delayed `checkout.session.expired` webhooks; a payment that still arrives is fulfilled (late payment, [domain.md](domain.md) §4.4). Expired, failed and cancelled book-and-pay orders always release their hold. Slot queries also treat holds with `HoldExpiresAt < now` as free, and booking such a slot ends the stale hold first (`AppointmentSlotChecks`), because the overlap constraint in the database still sees it.

## 6. Refunds
- Policy ([domain.md](domain.md) §4.3): cancellations give the client a **credit**, not money.
- If the trainer still wants to refund money, they do it in the **Stripe Dashboard**. The `charge.refunded` webhook updates `RefundedAmount`. The trainer then cancels or adjusts the ClientPackage manually in the app.
- **(later)** Refund button in the admin UI (Stripe Refund API).

## 7. Configuration
| Key (appsettings / env / user-secrets) | Notes |
|---|---|
| `Stripe:SecretKey` | `sk_test_…` in dev, `sk_live_…` in prod. **Secret.** |
| `Stripe:WebhookSecret` | `whsec_…` from the Dashboard webhook endpoint, or from `stripe listen` in dev. **Secret.** |
| `Stripe:WebhookTolerance` | optional, default `00:05:00` (accepted signature age) |
| `Stripe:UseFakeGateway` | `true` = `FakePaymentGateway` + dev page `/dev/fake-checkout`, no Stripe account needed. Default `true` in `appsettings.Development.json`, `false` otherwise. **The app refuses to start if it is set in Production.** |
| `App:BaseUrl` | e.g. `https://app.coachdili.ch`, used for success/cancel URLs (`/checkout/success?orderId=…`, `/checkout/cancelled?orderId=…`) |

Business settings (`Payments.CheckoutTimeoutMinutes`, currency) are DB settings, see [settings.md](settings.md). Stripe keys are **never** stored in the database or exposed to the frontend.

## 8. Local development
0. Without a Stripe account nothing is needed: Development uses the fake gateway. Its checkout page `/dev/fake-checkout` (proxied by Vite) has *Pay* and *Cancel* buttons; *Pay* stores a `checkout.session.completed` event in the inbox, so the normal processing runs.
1. To use real Stripe test mode, disable the fake and set the keys: `dotnet user-secrets set "Stripe:UseFakeGateway" "false"` and `dotnet user-secrets set "Stripe:SecretKey" "sk_test_…"`.
2. Forward webhooks with the Stripe CLI. Either run `stripe listen --forward-to https://localhost:7100/api/webhooks/stripe --skip-verify` locally, or put `STRIPE_API_KEY=sk_test_…` in `.env` and start `docker compose --profile stripe up -d stripe-cli`.
3. Copy the printed `whsec_…` into `Stripe:WebhookSecret`.
4. Pay with the test card `4242 4242 4242 4242`, any future expiry date and any CVC. Trigger events manually with `stripe trigger checkout.session.completed`.

## 9. Testing
- Application tests: substitute `IPaymentGateway` with NSubstitute.
- Integration tests: replace `IPaymentGateway` with an in-memory `FakePaymentGateway`. Post webhook payloads signed with a test secret: header `t=<ts>,v1=<HMAC-SHA256(secret, "<ts>.<payload>")>`. Test invalid signatures, duplicate events, amount mismatches, expiry, the late-payment edge case and concurrent fulfilment.
- E2E/local without a Stripe account: configuration `Stripe:UseFakeGateway=true` registers `FakePaymentGateway`. Its "checkout URL" points to a dev-only page (`/dev/fake-checkout?sessionId=…`) with *Pay* / *Cancel* buttons. *Pay* stores a Stripe-shaped `checkout.session.completed` event in the inbox (expiring a session stores `checkout.session.expired`), so the real processing pipeline runs; *Cancel* redirects to the cancel URL like Stripe does. Integration tests run with the fake gateway and a test webhook secret; the real gateway is tested against a recording HTTP handler. A startup guard **fails the app** if this flag is set in the Production environment.
- **No real Stripe calls in CI.** Manual checks against Stripe test mode are documented in the PR.
