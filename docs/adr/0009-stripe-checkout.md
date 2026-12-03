# ADR-0009: Online payments with Stripe Checkout

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
Clients should be able to buy packages and single sessions online, and book and pay a single session in one step. The practice is in Switzerland (CHF, TWINT is popular). PCI scope and implementation effort should be minimal.

## Decision
- Use **Stripe** with **Stripe Checkout** (hosted page, redirect), not the embedded Payment Element.
- Fulfil orders only through **verified webhooks**, stored in an inbox table and processed idempotently.
- Keep manual payment recording for on-site payments.
- Hold book-and-pay slots for the Checkout session lifetime (≥ 30 min, a Stripe constraint).
- Refunds: cancellations return a credit. Money refunds are done in the Stripe Dashboard and mirrored via webhook.
- Stripe is accessed only through the `IPaymentGateway` port, with the `Stripe.net` SDK in Infrastructure.

Details: [payments.md](../payments.md).

## Consequences
- + PCI SAQ A, no card data and no Stripe.js in our frontend, a simple CSP. TWINT, cards and wallets are configurable in the Dashboard.
- + Stripe can be replaced behind `IPaymentGateway`.
- − Redirect UX instead of an embedded form; branding is limited to Stripe's Checkout customization.
- − Slot holds of at least 30 minutes for book-and-pay.
- − Stripe fees; the account and webhook endpoint must be set up per environment.
