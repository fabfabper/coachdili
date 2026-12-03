# Payments (Stripe)

Decision: [ADR-0009](adr/0009-stripe-checkout.md). Business rules: [domain.md](domain.md) §4.3–4.6 and §5.

## 1. Overview
- Online payments use **Stripe Checkout** (hosted payment page, redirect). Card data never touches our servers or frontend (PCI SAQ A). No Stripe.js or Payment Element is needed.
- Payment methods are configured in the **Stripe Dashboard**: cards, Apple Pay / Google Pay, TWINT. **Only enable instant payment methods.** Delayed methods (e.g. bank debits) break the slot hold of book-and-pay. If such methods are ever enabled, they must be restricted to `BuyProduct` orders.
- Manual payments (cash, bank transfer, on-site TWINT/card) are still recorded by the trainer. Stripe is not involved for those.
- Currency = `Practice.Currency` (default CHF). Stripe amounts are in **minor units** (`long`, e.g. CHF 120.00 → `12000`). Convert only in Infrastructure.

## 2. Architecture
```
Application                          Infrastructure
  IPaymentGateway  ◄────────────────  StripePaymentGateway  (Stripe.net SDK)
    CreateCheckoutSession(order, client, product, urls, expiresAt, ct) → { SessionId, Url }
    ExpireCheckoutSession(sessionId, ct)
  Orders/…  commands & handlers       Payments/Stripe/
  Payments/HandleStripeEvent/…          StripeWebhookEndpoint (Api) → verifies signature → inbox
                                        StripeOptions (SecretKey, WebhookSecret) – secrets, NOT in DB
                                        StripeCustomerMap table (ClientId ↔ cus_…)
```
- Only Infrastructure references `Stripe.net`. Domain and Application know only opaque string IDs.
- A Stripe Customer is created lazily per client on the first checkout and stored in `stripe_customers`. Only these fields are sent to Stripe: email, full name, and `metadata.clientId`. **Never** send trainer notes or other personal data.

## 3. Checkout flow (`BuyProduct` and `BookAndPay`)
1. The client calls `POST /api/me/orders` (buy product) or `POST /api/me/appointments/checkout` (book and pay).
2. The handler validates the rules, then creates the `Order` (`Pending`, `ExpiresAt`). For book-and-pay it also creates an `Appointment` (`PendingPayment`, `HoldExpiresAt = ExpiresAt`). Both are saved in **one transaction**.
3. `IPaymentGateway.CreateCheckoutSession` is called with these parameters:
   - `mode=payment`, one line item built from the order snapshot (`price_data`, product name, quantity 1)
   - `client_reference_id = orderId`, `metadata.orderId`, `metadata.clientId`
   - `customer = cus_…`, `locale` = client language
   - `expires_at = order.ExpiresAt` (Stripe: 30 min – 24 h)
   - `success_url = {PublicBaseUrl}/checkout/success?orderId={orderId}`
   - `cancel_url = {PublicBaseUrl}/checkout/cancelled?orderId={orderId}`
   - **Idempotency key** = `checkout-{orderId}`
4. The API stores `StripeCheckoutSessionId` and returns `201 { orderId, checkoutUrl }`. The frontend sets `window.location.href = checkoutUrl`.
5. The client pays on Stripe and is redirected to `success_url`. The success page **does not trust the redirect**: it polls `GET /api/me/orders/{id}` until the status is `Paid` (or shows "processing" after ~30 s).
6. Stripe sends the webhook → fulfilment (§4).
7. `cancel_url` → the frontend calls `POST /api/me/orders/{id}/cancel` → `ExpireCheckoutSession` → order `Cancelled`, and the slot hold is released.

If creating the Stripe session fails, the handler returns `Payments.ProviderUnavailable` (503). The order is marked `Failed` and the hold is released.

## 4. Webhooks
- Endpoint: `POST /api/webhooks/stripe`. It is anonymous, **excluded from antiforgery**, and not rate-limited per IP.
- It reads the **raw body** and verifies the signature with `EventUtility.ConstructEvent(json, header["Stripe-Signature"], WebhookSecret)`. If the signature is invalid → 400.
- **Inbox pattern:** the endpoint stores the event (`stripe_events`: event id **unique**, type, payload, received at) and returns 200 immediately. Duplicate event ids are ignored, which makes processing idempotent. A background processor handles stored events through Application commands, retries with backoff, and marks them processed or failed.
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
  - for book-and-pay: assigns the credit and sets the appointment to `Scheduled`, or applies the late-payment edge case
  - raises domain events (emails)
- Always re-read the order from our DB. Amount and product come from the **order snapshot**, never from webhook metadata alone. Verify that `amount_total` and `currency` match the order. On a mismatch, log a warning, mark the event failed and alert the trainer.

## 5. Hold expiry safety net
A background job runs every minute. It expires `Pending` orders and `PendingPayment` appointments whose `ExpiresAt` has passed. This covers lost or delayed `checkout.session.expired` webhooks. Slot queries also treat holds with `HoldExpiresAt < now` as free.

## 6. Refunds
- Policy ([domain.md](domain.md) §4.3): cancellations give the client a **credit**, not money.
- If the trainer still wants to refund money, they do it in the **Stripe Dashboard**. The `charge.refunded` webhook updates `RefundedAmount`. The trainer then cancels or adjusts the ClientPackage manually in the app.
- **(later)** Refund button in the admin UI (Stripe Refund API).

## 7. Configuration
| Key (appsettings / env / user-secrets) | Notes |
|---|---|
| `Stripe:SecretKey` | `sk_test_…` in dev, `sk_live_…` in prod. **Secret.** |
| `Stripe:WebhookSecret` | `whsec_…` from the Dashboard webhook endpoint, or from `stripe listen` in dev. **Secret.** |
| `App:PublicBaseUrl` | e.g. `https://app.coachdili.ch`, used for success/cancel URLs |

Business settings (`Payments.CheckoutTimeoutMinutes`, currency) are DB settings, see [settings.md](settings.md). Stripe keys are **never** stored in the database or exposed to the frontend.

## 8. Local development
1. Create a Stripe account and use **test mode** keys: `dotnet user-secrets set "Stripe:SecretKey" "sk_test_…"`.
2. Forward webhooks with the Stripe CLI. Either run `stripe listen --forward-to https://localhost:7100/api/webhooks/stripe --skip-verify` locally, or put `STRIPE_API_KEY=sk_test_…` in `.env` and start `docker compose --profile stripe up -d stripe-cli`.
3. Copy the printed `whsec_…` into `Stripe:WebhookSecret`.
4. Pay with the test card `4242 4242 4242 4242`, any future expiry date and any CVC. Trigger events manually with `stripe trigger checkout.session.completed`.

## 9. Testing
- Application tests: substitute `IPaymentGateway` with NSubstitute.
- Integration tests: replace `IPaymentGateway` with an in-memory `FakePaymentGateway`. Post webhook payloads signed with a test secret: header `t=<ts>,v1=<HMAC-SHA256(secret, "<ts>.<payload>")>`. Test invalid signatures, duplicate events, amount mismatches, expiry, the late-payment edge case and concurrent fulfilment.
- E2E/local without a Stripe account: configuration `Stripe:UseFakeGateway=true` registers `FakePaymentGateway`. Its "checkout URL" points to a dev-only page (`/dev/fake-checkout?orderId=…`) with *Pay* / *Cancel* buttons, which simulate the webhooks. A startup guard **fails the app** if this flag is set in the Production environment.
- **No real Stripe calls in CI.** Manual checks against Stripe test mode are documented in the PR.
