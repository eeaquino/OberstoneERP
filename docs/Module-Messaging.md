# Module messaging — Anoi.ModuleMessenger 1.0.2

Mandatory reference for future OberstoneERP modules. API names and namespaces below were verified against the README embedded in the local `H:\Nuget\Anoi.ModuleMessenger.EntityFrameworkCore.1.0.1.nupkg` (including its interface reference). Examples are implementation templates, not existing handlers.

## Architecture and package references

The modular monolith uses .NET 11 with runtime async enabled, module class libraries under `src/Modules`, and the shared [OberstoneDbContext](../OberstoneERP/OberstoneDbContext.cs). Messaging adds a transactional outbox, permanent event log, and independent consumer watermarks to that same database. The default in-process transport is sufficient; do not introduce a broker or distributed transactions for module communication.

- Host: `Anoi.ModuleMessenger.Contracts`, `Anoi.ModuleMessenger.DependencyInjection`, and `Anoi.ModuleMessenger.EntityFrameworkCore`, all **1.0.2**. Core and default transport dependencies are transitive.
- Modules: `Anoi.ModuleMessenger.Contracts` **1.0.2**, inherited through `src/Modules/Directory.Build.props`. Do not add infrastructure dependencies to every module. Put EF-aware transaction orchestration in the host/infrastructure layer; modules depend on contracts.
- Restore `Anoi.ModuleMessenger.*` only from the **Local** NuGet source at `H:\Nuget`; source mapping must not redirect unrelated packages to Local.

### Verified namespaces

| API | Namespace |
|---|---|
| `IIntegrationEvent`, `IIntegrationEventHandler<T>`, `IEventPublisher`, `ITransactionContext` | `Anoi.ModuleMessenger.Contracts` |
| `AddReliableErpMessaging`, `MessagingConfigBuilder` (including `UseEntityFrameworkCore<TDbContext>`) | `Anoi.ModuleMessenger.DependencyInjection` |
| `ApplyErpMessagingSchema`, `EfTransactionContext` | `Anoi.ModuleMessenger.EntityFrameworkCore` |
| `IOutboxStorage`, `IEventStoreStorage`, `IConsumerOffsetStorage`, `IOutboxAdminStorage` | `Anoi.ModuleMessenger.Storage` |
| `IUpcaster<TSource,TTarget>`, `IUpcasterRegistry` | `Anoi.ModuleMessenger.Contracts.Versioning` |
| `IMessageTransport` | `Anoi.ModuleMessenger.Transport.Abstractions` |

### Host setup

In [OberstoneDbContext](../OberstoneERP/OberstoneDbContext.cs), retain all module model registrations and add `modelBuilder.ApplyErpMessagingSchema()` inside `OnModelCreating` (import `Anoi.ModuleMessenger.EntityFrameworkCore`). After registering that DbContext, configure messaging **once** in [Program](../OberstoneERP/Program.cs):

```csharp
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using OberstoneERP;

builder.Services.AddReliableErpMessaging(config =>
{
    config.UseEntityFrameworkCore<OberstoneDbContext>();
    // No handlers exist yet: no AddConsumer calls or assembly scans.
});
```

The EF setup supplies all three durable storage interfaces. Do not register fake consumers, no-op handlers, or volatile sample storage just to make startup succeed.

## Consumer ownership and registration

Every consuming module has a stable, unique consumer name, for example `Finance.AccountsPayable`, `Finance.GeneralLedger`, or `Inventory.Receiving`. Do not use a shared name such as `Finance` or `Accounting` for different modules. Names identify persisted watermarks; renaming creates a new consumer and replays history, so treat renames as reviewed data migrations.

When real handlers are introduced, add their registrations to the existing host configuration:

```csharp
// Future example only: ReceiptPostedHandler does not exist today.
config.RegisterHandler<ReceiptPostedHandler>("Finance.AccountsPayable");
```

`RegisterHandler<THandler>(consumerName)` assigns one handler to its owner. Use individual registration when multiple modules' handlers share an assembly. `RegisterHandlersFromAssemblyContaining<T>(consumerName)` assigns **every** handler in that assembly to the consumer; use it only for an assembly wholly owned by that consumer. Named handler registration automatically registers the consumer; separate `AddConsumer` is unnecessary. Multiple handlers for one event each own their effects and deduplication.

### Fail-fast constraints

`AddReliableErpMessaging` rejects missing outbox/event-store/offset storage, a second messaging registration on the same service collection, scans of assemblies without handlers, unassigned handler assemblies when multiple consumers exist, consumers with no handlers, and open-generic handlers. Catch-up failure fails startup by default (`FailOnCatchUpError(true)`); do not suppress it without an explicit availability/recovery decision. Internal handlers are included in assembly scanning.

## Event contracts and tenant isolation

Use immutable, purpose-specific DTO records in a stable contract assembly. Events describe completed business facts; never serialize EF entities, tracked objects, navigation graphs, DbContexts, or secrets. Avoid module-to-module implementation dependencies; share only explicit event contracts.

```csharp
using Anoi.ModuleMessenger.Contracts;

[EventName("Erp.Inventory.Receiving.GoodsReceiptPosted")]
public sealed record GoodsReceiptPostedV1 : IIntegrationEvent
{
    public required Guid EventId { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public required Guid TenantId { get; init; }
    public required Guid CompanyId { get; init; }
    public required Guid ReceiptId { get; init; }
    public required Guid PurchaseOrderId { get; init; }
}
```

Generate one EventId per business fact and retain it through retries, replay, and upcasting. Include explicit TenantId/CompanyId for company-scoped facts. At publication validate authenticated tenant/company scope and referenced records; at consumption reject empty IDs, verify company belongs to tenant, and validate every referenced record belongs to that same scope **before** side effects. Background consumers must establish scope from the validated payload, not an HTTP request or ambient/default tenant. Add negative cross-tenant/company tests.

`EventNameAttribute` is in `Anoi.ModuleMessenger.Contracts` (verified from the local Contracts package XML). Give events a stable explicit logical name as above; without it naming defaults to the CLR type identity. A stable logical name does not by itself make arbitrary CLR type renames replay-safe.

Version public contracts explicitly (for example V1 → V2). Keep existing stored CLR type/name identities resolvable: assembly or namespace renames can break historical replay. Add compatible fields carefully; use `IUpcaster<TSource,TTarget>` for incompatible changes and register upcasters in the host. Upcasters preserve EventId, Timestamp, and tenant/company scope, transform on read, and never rewrite permanent history. Test old serialized payloads and every supported upcaster chain.

## Atomic publishing

The business changes and outbox insert must use the **same actual database transaction**, connection, and unit of work. This host/infrastructure template accepts a callback that stages the module's business changes on the supplied shared context:

```csharp
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OberstoneERP;

public static async Task CommitReceiptAsync(
    OberstoneDbContext db,
    IEventPublisher publisher,
    GoodsReceiptPostedV1 message,
    Func<OberstoneDbContext, CancellationToken, Task> stageBusinessChanges,
    CancellationToken ct)
{
    // Validate scope and business preconditions before staging/publishing.
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    await stageBusinessChanges(db, ct);
    await publisher.PublishAsync(message, new EfTransactionContext(tx), ct);
    await db.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);
}
```

`EfTransactionContext` accepts an `IDbContextTransaction` or raw `DbTransaction`. `EfTransactionContext.From(db)` wraps an already-open transaction and throws when none exists. Never pass a detached/different context transaction, publish after committing business data, or let outbox publishing commit separately. When using a provider execution strategy, retry the entire transactional unit according to that provider's rules and retain the event identity. Verify rollback of both writes on either failure.

## Handler idempotency

Delivery and replay are **at least once**, not exactly once. A watermark/recent processed-ID window is not a substitute for durable application deduplication: a crash can happen after effects commit but before checkpointing.

The following illustrative EF-aware adapter belongs in infrastructure; `ProcessedIntegrationEvent` is a future application-owned receipt entity, not a package type. Module-specific effects and payload-scope validation must be implemented before registering this handler:

```csharp
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP;

public sealed class ReceiptPostedHandler(OberstoneDbContext db)
    : IIntegrationEventHandler<GoodsReceiptPostedV1>
{
    private const string Consumer = "Finance.AccountsPayable";
    private const string Effect = "ReceiptPostedHandler";

    public async Task HandleAsync(GoodsReceiptPostedV1 message, CancellationToken ct = default)
    {
        // Validate tenant/company and all referenced records first.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var receipts = db.Set<ProcessedIntegrationEvent>();
        if (await receipts.AnyAsync(x => x.ConsumerName == Consumer
            && x.HandlerName == Effect && x.EventId == message.EventId, ct))
            return;

        // Apply AP business/projection changes using db and validated scope here.
        receipts.Add(new ProcessedIntegrationEvent
        {
            ConsumerName = Consumer, HandlerName = Effect, EventId = message.EventId,
            TenantId = message.TenantId, CompanyId = message.CompanyId
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
```

Create the receipt entity/model with a **database unique key on (ConsumerName, HandlerName, EventId)**, and TenantId/CompanyId for audit and scope checks. HandlerName distinguishes independent effects when one consumer has several handlers for the same event. The receipt and all local business effects commit in one transaction. A pre-check alone races: let uniqueness enforce concurrent deduplication; roll back on collision, then verify the matching receipt in a fresh unit of work and treat only that proven duplicate as success. Do not swallow arbitrary database exceptions. Retain receipts for as long as the corresponding effects must remain replay-safe.

Do not make irreversible network calls inside this transaction and claim atomicity. Stage further work in an outbox, or use an external API's durable idempotency key derived from event/handler identity.

## Consistency, retries, and recovery

Cross-module effects are **eventually consistent**. A publisher's successful commit means its business change and outbox message are durable, not that downstream handlers have completed. Design UI/workflows with pending states and compensating business actions; do not wait synchronously for consumer completion or introduce distributed transactions/two-phase commit.

Relay defaults: polling every 5 seconds, retry base **30 seconds**, doubling per failure (30, 60, 120, …), capped at **900 seconds / 15 minutes**, with `MaxRetryCount = 3`. Lease duration defaults to 30 seconds. The default retry budget may dead-letter a prolonged outage before reaching the cap; adjust only with measured operational requirements. A failed message releases its lease but cannot be claimed again until its retry delay elapses. These are relay settings, not a guarantee of independent automatic retries for every handler path.

Resolve `IOutboxAdminStorage` (`Anoi.ModuleMessenger.Storage`) in a DI scope to inspect `GetDeadLettersAsync(100, ct)` results (Envelope, RetryCount, LastError). Diagnose and repair the handler/upcaster/storage cause before calling `RequeueAsync(eventId, ct)`. Requeue preserves event identity/payload and only changes an unpublished, unleased dead letter; inspect its returned bool. A poison event already in the log can still block its consumer watermark. Protect admin operations with authorization and audit; do not manually delete event history or advance watermarks to hide failures. Test that a failed consumer does not cause a healthy consumer's independent effects to be skipped.

## Schema and migration procedure (no database update performed)

The model adds four tables: `__Erp_OutboxMessages`, `__Erp_EventLog`, `__Erp_EventLogPosition`, and `__Erp_ConsumerOffsets`. Apply schema changes before deploying workers against a database missing those tables. This document does **not** create/apply migrations or update any database.

1. Validate the complete shared model before invoking EF tooling. The runnable host and non-starting design-time factory are now implemented; the incorrect Taxes/Treasury enum defaults are fixed. Integration verification is also resolving legacy ambiguous relationships and duplicate table names. Do not infer model readiness from a successful compilation. Select the intended provider and safe design-time configuration; do not point tooling at production by default.
2. After model setup, generate and review a migration (run manually when authorized):
   ```powershell
   dotnet ef migrations add AddModuleMessaging --project OberstoneERP/OberstoneERP.csproj --startup-project OberstoneERP/OberstoneERP.csproj --context OberstoneDbContext
   dotnet ef migrations script --project OberstoneERP/OberstoneERP.csproj --startup-project OberstoneERP/OberstoneERP.csproj --context OberstoneDbContext --output AddModuleMessaging.sql
   ```
3. Review provider-specific SQL, GUID mappings, UTC timestamps, table/index names, EventId uniqueness, lease/retry columns, and consumer offsets. Event-log `SequenceNumber` must **not** be a database-generated identity/sequence: the application allocates it under the transactional sequence-head lock.
4. For an existing messaging database, preserve historical sequence numbers, remove database-generated sequence behavior, initialize/repair the singleton event-log head (`Id = 1`) from the maximum historical sequence, and preserve offsets/event IDs. Back up and validate data first; no destructive reset of history.
5. Test reviewed scripts and rollback/deployment ordering on disposable SQL Server, PostgreSQL, and MySQL/MariaDB databases as applicable. Provider-specific migrations may require separate migration assemblies rather than reusing one provider's SQL.
6. Apply only through the approved deployment process after review. Do **not** run `dotnet ef database update`, automatic startup migration, or `EnsureCreated` as part of this integration/documentation task.

Setup handlers now use `__Setup_EventReceipts` keyed by consumer/effect/EventId with tenant and SHA-256 concrete-payload identity, atomically committed with their effects. Reusing an EventId with altered scope/payload is rejected. HTTP writes use `__Setup_RequestReceipts`, scoped by tenant/company/user/route/key; request fingerprints include If-Match, and replay rechecks the permissions captured on the original command. These tables and every owner projection require reviewed migrations. Setup writes and receipt transactions use Serializable isolation; production-provider serialization/deadlock behavior must be tested, not inferred from SQLite.

## EF Core 10 storage compatibility and operations

Live host verification found that the 1.0.1 EF storage binaries reference `Microsoft.EntityFrameworkCore.Query.SetPropertyCalls<T>`, removed in EF10. The 1.0.2 `net11.0` package still declares EF Core 9.0.23 dependencies. The host uses 1.0.2 Contracts/Core/DI and the package's EF entity schema but registers [EF10-native storage](../OberstoneERP/Setup/Ef10MessagingStorage.cs) **after** `AddReliableErpMessaging(...UseEntityFrameworkCore<OberstoneDbContext>())`. This replaces outbox/admin, event-log and consumer-offset storage only; it does not downgrade EF or edit local NuGet packages.

Storage joins caller transactions for publication, owns Serializable transactions for background mutations, and acquires a real singleton sequence-head row write lock. Claims, renewals, retry-due timestamps, deadletters, immutable replay and monotonic offsets use the actual package fields. This intentionally serializes messaging writers. SQLite timestamp filtering materializes the eligible backlog under the lock; production capacity and head-lock contention require measurement. Package `Payload` is **GZip-compressed JSON bytes**, not text; use registered `IEventSerializer.DeserializePayload<TEvent>` or bounded decompression for infrastructure inspection.

[Storage tests](../tests/OberstoneERP.Setup.IntegrationTests/Ef10StorageTests.cs) exercise the actual package publisher/relay, rollback, leases/retry/requeue, replay/offsets and independent-connection contention. Live [HTTP bootstrap](../tests/OberstoneERP.Setup.IntegrationTests/HttpJourneyTests.cs) and [manufactured release](../tests/OberstoneERP.Setup.IntegrationTests/ManufacturedPartJourneyTests.cs) verification also run real consumer handlers. Production-provider results remain separate from schema-generation results.

The scoped [operations API](Setup-Messaging-Operations.md) provides status, bounded deadletters, event polling and audited requeue. Global sequence/consumer-lag information requires explicit system-admin capability. Requeue plus its durable audit and HTTP idempotency receipt commit atomically; it preserves original event identity. There is no automatic projection reset/rebuild endpoint. Review [deployment/backfill safeguards](Setup-Deployment-Review.md) before replaying owner exports or changing existing offsets.

## Required tests before introducing a module consumer

- [ ] Business-write failure, publish failure, cancellation, and pre-commit failure roll back both business changes and outbox; success commits both.
- [ ] Duplicate delivery, replay, concurrent duplicates, and crash after effects but before checkpoint yield each handler's effect once through transactional event-ID deduplication.
- [ ] Offline/new consumer replays missed history with its own stable name; restart resumes correctly without watermark gaps.
- [ ] Failure isolation: one failing handler/consumer does not lose other consumers' events/effects; failed consumer does not checkpoint past poison events.
- [ ] Retry delay starts at 30 seconds, doubles and caps at 15 minutes; exhaustion dead-letters; operator requeue preserves identity and safely recovers after repair.
- [ ] Lease expiry, process restart, concurrent claims, and sequence-head allocation preserve durability and replay ordering.
- [ ] Tenant/company mismatch, missing scope, and cross-scope referenced IDs cause no side effects.
- [ ] Historical contract deserialization/upcasting works; immutable history and original event identity survive evolution.
- [ ] Startup rejects duplicate registration, missing storage, empty assembly scans, empty consumers, ambiguous ownership, and open-generic handlers.
- [ ] Real transactional integration tests run on every supported production provider: SQL Server, PostgreSQL, MySQL/MariaDB. EF InMemory/SQLite-only tests cannot prove the provider matrix.
- [ ] Migration scripts and upgrades preserve history and consumer progress without applying changes to production during development.
