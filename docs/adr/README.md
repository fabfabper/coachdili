# Architecture Decision Records

Short records of significant decisions. Add a new ADR (next number, `NNNN-kebab-title.md`, using [template.md](template.md)) whenever you make a decision that future contributors/agents would otherwise question or reverse. Never rewrite an accepted ADR — supersede it with a new one.

| # | Title | Status |
|---|---|---|
| [0001](0001-clean-architecture.md) | Clean Architecture with feature-first folders | Accepted |
| [0002](0002-cqrs-without-mediatr.md) | CQRS with self-written dispatcher (no MediatR) | Accepted |
| [0003](0003-dbcontext-abstraction.md) | `IAppDbContext` instead of repositories | Accepted |
| [0004](0004-cookie-auth-same-origin.md) | Identity cookie auth, SPA served same-origin | Accepted (hosting part superseded by 0011) |
| [0005](0005-postgresql-efcore.md) | PostgreSQL with EF Core | Accepted |
| [0006](0006-styling-pending.md) | Styling / UI library | **Pending** |
| [0007](0007-frontend-stack.md) | React + Vite SPA stack | Accepted |
| [0008](0008-dotnet-10-lts.md) | .NET 10 LTS | Accepted |
| [0009](0009-stripe-checkout.md) | Online payments with Stripe Checkout | Accepted |
| [0010](0010-settings-in-database.md) | Business settings stored in the database | Accepted |
| [0011](0011-hosting-vercel-azure.md) | Hosting: frontend on Vercel, API + DB on Azure | Accepted |
