# Roadmap & task backlog

Each task is sized for **one agent PR**. Do the tasks of a milestone in order; a task may start when its dependencies are merged.
Tick a task off here in the same PR that completes it.

Task ID format: `M<milestone>-<nr>`. Use it in branch names and PR titles.

---

## M0 — Foundation
| ID | Task | Depends on |
|---|---|---|
| [x] M0-1 | **Backend skeleton**: `backend/CoachDili.slnx`, 4 src + 4 test projects, `Directory.Build.props`, `Directory.Packages.props`, project references following the dependency rule, empty `AddApplication`/`AddInfrastructure`, `Program.cs` with health check `/health`. Architecture tests for the layer rules. | – |
| [x] M0-2 | **Shared kernel**: `Entity`, `AggregateRoot` (domain events), `Result`/`Result<T>`/`Error`/`ErrorType`, strongly typed ID pattern, `Money`, `Email` value objects + tests. | M0-1 |
| [x] M0-3 | **CQRS plumbing**: `ICommand`/`IQuery`/handlers, Scrutor registration, Logging/Validation/Transaction decorators, domain-event dispatch, `Result.ToProblem()` mapping, global exception handler, ProblemDetails. Tests. | M0-2 |
| [x] M0-4 | **Persistence**: `AppDbContext` (Identity + schemas `identity`/`app`), Npgsql, snake_case naming, ID converters convention, auditing interceptor, initial migration, auto-migrate in Development, Data Protection keys in DB. Integration test fixture (Testcontainers + Respawn + `WebApplicationFactory`). | M0-3 |
| [x] M0-5 | **API conventions**: `IEndpointGroup` discovery, OpenAPI + Scalar (dev), JSON options (string enums), antiforgery filter on `/api` (excluding `/api/webhooks`), fallback authorization policy, rate limiter registration, SPA static hosting + fallback. | M0-4 |
| [x] M0-6 | **Frontend skeleton**: Vite React TS in `/frontend`, pnpm, ESLint/Prettier, Vitest + Testing Library + MSW setup, React Router with layouts (public / trainer / client), TanStack Query, i18next (de/en, `common`/`errors` namespaces), Vite proxy `/api` → `https://localhost:7100`, `generate:api` script, `shared/api/client.ts`. Minimal unstyled pages. | – |
| [x] M0-7 | **CI**: GitHub Actions workflow per [testing.md](testing.md) §3 (without e2e), Dependabot for NuGet/npm/actions. | M0-1, M0-6 |
| [x] M0-8 | **Container**: multi-stage `Dockerfile` (build frontend → copy into API `wwwroot` → publish API), EF migration bundle, `app` service in `docker-compose.yml` under a profile. | M0-5, M0-6 |

## M1 — Authentication, accounts & settings
| ID | Task | Depends on |
|---|---|---|
| [x] M1-1 | Identity configuration, cookie settings, roles, trainer seeding, `ICurrentUser`, policies (see [auth.md](auth.md)). | M0-5 |
| [x] M1-2 | Auth endpoints: antiforgery, login, logout, me + integration tests (incl. lockout, rate limit). | M1-1 |
| [x] M1-3 | Email infrastructure: `IEmailSender` (SMTP → Mailpit in dev), bilingual templates, outbox table + background processor. | M0-4 |
| [x] M1-4 | Password forgot/reset/change endpoints. | M1-2, M1-3 |
| [x] M1-5 | Frontend: auth provider (`/me`), login page, logout, forgot/reset password pages, `RequireRole` guards, 401 handling, language switcher. | M0-6, M1-4 |
| [x] M1-6 | **Practice settings backend**: `PracticeSettings` aggregate with all settings from [settings.md](settings.md) §3 + defaults migration, `ISettingsProvider` with HybridCache + invalidation, `GET/PUT /api/trainer/settings`, `GET /api/public/settings`. Tests incl. validation ranges, concurrency and the currency lock. | M1-1 |
| [x] M1-7 | **Settings admin UI** (`/trainer/settings`): grouped form, help texts (de/en), 409 handling. Frontend loads public settings at startup. | M1-6, M1-5 |

## M2 — Client management
| ID | Task | Depends on |
|---|---|---|
| [x] M2-1 | `Client` aggregate + EF config + migration + domain tests. | M0-4 |
| [x] M2-2 | Trainer endpoints: create, update, get by id, list (search/paging/status filter), archive, reactivate. | M2-1, M1-1 |
| [x] M2-3 | Invitation: `POST /api/trainer/clients/{id}/invite`, `POST /api/auth/invitations/accept`, email; archiving locks the login. | M2-2, M1-3 |
| [x] M2-4 | Frontend (trainer): client list, detail, create/edit form, archive/reactivate, invite button with status. | M2-3, M1-5 |
| [x] M2-5 | Frontend: invitation acceptance page (set password). Client profile page (`/api/me/profile` GET/PUT: phone, language). | M2-3, M1-5 |

## M3 — Products, packages & payments
| ID | Task | Depends on |
|---|---|---|
| [x] M3-1 | `Package` product aggregate (`Kind` Package/SingleSession, `IsAvailableOnline`, `SortOrder`) + trainer CRUD endpoints (activate/deactivate). | M2-1, M1-6 |
| [x] M3-2 | `ClientPackage`: trainer sale (snapshot, price override, validity), extend, cancel; credit computation and selection rules. Domain tests for every rule in [domain.md](domain.md) §4.3. | M3-1 |
| [x] M3-3 | Manual `Payment`: record, void, list per client; outstanding amount per ClientPackage and per client. | M3-2 |
| [x] M3-4 | Client read endpoints: `/api/me/packages` (credits, validity), `/api/me/payments`. | M3-3 |
| [x] M3-5 | **Stripe infrastructure**: `IPaymentGateway` + `StripePaymentGateway` (Stripe.net), `StripeOptions` with secrets, Stripe customer mapping, webhook endpoint with signature verification, `stripe_events` inbox + processor, `FakePaymentGateway` + dev fake-checkout page, Stripe CLI compose profile docs. Tests with signed payloads. | M0-5, M1-3 |
| [x] M3-6 | **Online purchase**: `Order` aggregate, `GET /api/me/shop`, `POST /api/me/orders`, `GET /api/me/orders/{id}`, cancel; fulfilment (`Paid` → ClientPackage + Stripe Payment), expiry/failed handling, `charge.refunded` → `RefundedAmount`, purchase confirmation email, `GET /api/trainer/orders`. Tests for idempotency and amount mismatch. | M3-2, M3-5 |
| [x] M3-7 | Frontend (trainer): products page (packages + single sessions); on client detail: sell product, packages with credits/outstanding, record/void payment; online orders list. | M3-3, M3-6, M2-4 |
| [x] M3-8 | Frontend (client): shop, checkout redirect, success (polling) / cancelled pages, my packages & payments. | M3-4, M3-6, M2-5 |

## M4 — Scheduling
| ID | Task | Depends on |
|---|---|---|
| [x] M4-1 | Availability rules & time off: domain + trainer endpoints + settings UI. | M1-6 |
| [x] M4-2 | `Appointment` aggregate: create (trainer), all status transitions incl. `PendingPayment`/`HoldExpired`, overlap + buffer rule, PostgreSQL exclusion constraint, credit reservation via ClientPackage selection. Replace the `hasFutureScheduledAppointments = false` placeholder in `CancelClientPackageCommandHandler` with a real query. Domain tests for every transition and rule. | M3-2 |
| [x] M4-3 | Slot calculation domain service + `GET /api/me/slots?from&to&clientPackageId|packageId` and trainer variant. Extensive tests incl. DST changes in `Europe/Zurich` and expired holds. | M4-1, M4-2 |
| [x] M4-4 | Trainer appointment endpoints: calendar range query, create, reschedule, cancel, complete, no-show, "to review" list. | M4-2 |
| [x] M4-5 | Client booking with credit: book (rules [domain.md](domain.md) §5), cancel (deadline → late cancel), list own appointments. | M4-3 |
| [x] M4-6 | **Book & pay**: `POST /api/me/appointments/checkout` (PendingPayment hold + BookAndPay order), confirmation on fulfilment, late-payment edge case, `HoldExpiryJob` (also expires pending `BuyProduct` orders past `ExpiresAt`), one pending book-and-pay per client. Concurrency tests (two clients, same slot). | M4-5, M3-6 |
| [x] M4-7 | Notifications: booked/cancelled/late-payment emails via outbox (domain event handlers). | M4-4, M4-6, M1-3 |
| [x] M4-8 | Frontend (trainer): calendar (day/week list view), appointment dialog, to-review list, pending-payment indicator. | M4-4 |
| [x] M4-9 | Frontend (client): booking flow (choose credit **or** single session → slot → confirm / pay), my appointments, cancel with deadline info from settings. | M4-6, M3-8 |

## M5 — Design
| ID | Task | Depends on |
|---|---|---|
| [x] M5-1 | **Design foundation** per [ADR-0006](adr/0006-styling-tailwind-shadcn.md): Tailwind CSS v4 + shadcn/ui behind the `shared/ui` wrappers (ESLint-enforced), central theme in `shared/ui/tokens.css` (palette, liquid-glass material strong on phones / moderate on desktop, light + dark, area accents, reduced-transparency fallbacks), wrappers migrated (Button, fields, Alert, Badge, Dialog as bottom sheet on phones), app shell with glass top bar, phone tab bar + "More" sheet and desktop sidebar. | M4 |
| [x] M5-2 | **Trainer area styling**: steel-teal accent, calendar (glass cards, sticky day pills, slot pills, appointment sheet), to-review, clients, products, orders, availability and settings on the glass cards. | M5-1 |
| [x] M5-3 | **Client area styling**: brand-teal accent, booking flow (step pill, option cards, slot pills, confirm), my appointments, shop, my packages, profile, checkout pages. | M5-1 |
| [x] M5-4 | **Calendar views (simple)**: own time grid in `shared/ui` (no calendar library; CSS Grid + theme tokens, practice time zone via `shared/lib/timeZone.ts`) behind a `CalendarView` wrapper (`days`, `events`, `onSelectEvent`, `onSelectSlot`). Trainer calendar: week time grid from `lg`, day time grid as an optional phone view (list stays the phone default); side-by-side layout for overlapping events, now-line, scroll to working hours. Tap an appointment → existing dialog, tap an empty slot → new appointment with preset date/time. No drag & drop. **shadcn Calendar** (`react-day-picker`) as month date picker wrapper: trainer "go to date", client booking (days with free slots marked, days outside the booking horizon disabled). Tests for the layout logic (overlaps, DST days) and the pickers; i18n (Monday first, 24 h). | M5-1, M4-8, M4-9 |

## M6 — Hardening & release
| ID | Task | Depends on |
|---|---|---|
| [ ] M6-1 | Trainer dashboard: today's appointments, to-review, outstanding payments, recent online orders, packages expiring soon. | M4 |
| [ ] M6-2 | Playwright E2E for critical journeys (incl. buy & book-and-pay with fake gateway) + CI e2e job. | M4 |
| [ ] M6-3 | Security review: headers (CSP, HSTS), rate limits, authorization test matrix, webhook hardening, PII-in-logs audit. | M4 |
| [ ] M6-4 | Data protection (DSG/GDPR): export client data, erase client (anonymize, incl. Stripe customer deletion), privacy page, terms & cancellation policy page. | M4 |
| [ ] M6-5 | Production deployment per [ADR-0011](adr/0011-hosting-azure.md): Azure App Service + Container Registry + PostgreSQL Flexible Server + Key Vault (Switzerland North), custom domain/TLS, GitHub Actions deploy with migration bundle, PostgreSQL backups and restore test, Stripe live-mode checklist (webhook endpoint, enabled payment methods, branding, receipts). _Infra (Bicep), deploy workflow and runbook done ([deployment.md](deployment.md)); open: provisioning, restore test, Stripe live checklist._ | M0-8 |

## Later (not scheduled)
- PWA: `vite-plugin-pwa`, installability, offline shell, web push reminders
- Appointment reminders, package low-credit/expiry emails
- Refunds from the admin UI (Stripe Refund API); clients paying outstanding trainer-sale amounts online
- Invoices / Swiss QR-bill, VAT / Stripe Tax
- Settings change history
- .NET Aspire AppHost for local orchestration and dashboards
- Calendar export (iCal feed per client)
- Trainer 2FA
