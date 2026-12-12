# AI Developer Instructions for OberstoneERP

## Project Structure Overview

OberstoneERP is a **modular monolith**, not separate provider-specific data projects. The solution is [OberstoneERP.slnx](OberstoneERP.slnx) and targets **.NET 11**. Keep runtime async enabled through [Directory.Build.targets](Directory.Build.targets) for all API, module, test, and verification projects.

- **Host:** [OberstoneERP](OberstoneERP/OberstoneERP.csproj), ASP.NET Core Web API using FastEndpoints. [Program.cs](OberstoneERP/Program.cs) composes module services and selects the EF Core provider.
- **Modules:** Class libraries under `src/Modules` (Finance, HR, Inventory, Manufacturing, Purchasing, Quality, Sales, Platform), organized as vertical slices with entities, entity configurations, and module DI extensions. See [Modules Overview](MODULES_OVERVIEW.md).
- **Persistence:** The shared [OberstoneDbContext](OberstoneERP/OberstoneDbContext.cs) aggregates module entity configurations. Module entities are not housed in a separate `OberstoneERP.Data.Entities` project, and SQL Server/PostgreSQL/MySQL are provider choices for this context, not separate data-layer projects.
- **Shared foundation:** Finance.Common supplies base entities and GUID-storage conventions. Keep tenant/company ownership and provider-independent GUID mappings consistent.

## Architectural Patterns and Conventions

- Maintain module boundaries and existing .NET naming, DI, and EF configuration conventions. Register new module services in the host and entity configurations in the shared context.
- Support SQL Server, PostgreSQL, and MySQL/MariaDB through the existing provider/GUID-storage abstraction. Review every supported provider when changing persistence, transactions, indexes, or migrations.
- Keep contracts separate from implementation dependencies; avoid circular module references. Do not assume every module must depend on all other modules or invent a repository abstraction absent from the code.
- Validate tenant and company scope at all application boundaries and in background processing. Never trust arbitrary payload IDs as authorization.
- Test business logic and use disposable real databases for transactional/provider integration tests; EF InMemory cannot validate relational atomicity.
- Document contract/entity changes and migration impacts. Generate/review migrations only when requested; never update a database without explicit authorization.

## API Client Requirements

Every API feature must include the reads and metadata a future frontend needs, not just write commands: scoped search and selection options, saved-ID hydration (including inactive historical selections), dependent filters, effective/inherited values and their sources, field-level validation, permissions/allowed actions, optimistic concurrency, audit, and asynchronous operation/readiness status. External clients query the owning module's public lookup APIs; backend modules use ModuleMessenger-fed local projections rather than synchronous cross-module calls or shared entity queries. No frontend implementation is implied.

For the first ERP delivery, follow the proposed [Part / Product / Revision implementation plan](docs/Part-Product-Revision-Implementation-Plan.md); resolve its review decisions before implementing. Future setup workflows must apply the same client-completeness and module-boundary principles.

## Mandatory Module Messaging Rules

Future cross-module business events must follow [Module Messaging](docs/Module-Messaging.md), using **Anoi.ModuleMessenger 1.0.2** from the **Local** source `H:\Nuget`.

1. Modules inherit `Anoi.ModuleMessenger.Contracts` through `src/Modules/Directory.Build.props`; the host references Contracts, DependencyInjection, and EntityFrameworkCore at 1.0.2. Keep implementation packages in host/infrastructure. Source-map only `Anoi.ModuleMessenger.*` to Local, not unrelated packages.
2. Use the shared OberstoneDbContext and durable EF storage. Register `AddReliableErpMessaging` once and apply its schema to the context. **Register only real concrete owner handlers, using the implementation assembly name as the stable consumer name. The setup composition root registers the implemented consumers individually through atomic effect/receipt wrappers; do not add fake consumers, no-op handlers, or scans of empty assemblies.**
3. Each actual consuming module has a unique stable name, such as `Finance.AccountsPayable` or `Finance.GeneralLedger`. Use individual `RegisterHandler<THandler>(consumerName)` when multiple consumers share an assembly; whole-assembly scanning assigns every handler to that consumer.
4. Publish with `IEventPublisher` and **EfTransactionContext wrapping the same business transaction**. Business changes and outbox insertion commit or roll back together. Never publish after the business commit or introduce distributed transactions.
5. Consumers are at-least-once and must implement durable event-ID deduplication atomically with their effects, with database-enforced uniqueness per consumer/handler effect. Watermarks alone do not guarantee exactly-once effects.
6. Use immutable versioned event DTOs, not entities/navigation graphs. Preserve EventId, Timestamp, and tenant/company scope through retries and upcasting; keep old contracts replayable and history immutable.
7. Validate TenantId/CompanyId and every referenced record's scope before publication and consumption. Background handlers cannot rely on HTTP request scope.
8. Design for eventual consistency, independent consumer progress, retries, and recovery. Default relay backoff is 30 seconds doubling to a 15-minute cap; inspect/repair dead letters via `IOutboxAdminStorage` before authorized requeue. Do not bypass fail-fast registration/catch-up errors or manually skip poison events.
9. Before enabling consumers, test rollback, duplicate/concurrent/crash delivery, offline replay, failure isolation, tenant/company rejection, contract upgrades, retries/dead letters, and every supported production provider. Follow the linked migration review/deployment checklist; do not apply database updates as part of wiring messaging.
