extern alias erp;
using RootDb = erp::OberstoneERP.OberstoneDbContext;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Storage;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.DependencyInjection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Purchasing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Actual registered catalog projection handlers, actual package envelopes, test-owned SQLite only.
/// These proofs do not certify complete owner verification, master backfill, cutover or final catch-up.</summary>
public sealed class ProjectionReplayCoordinatorTests
{
    private static readonly string[] Owners = ["Inventory.Common", "Purchasing.Common", "Manufacturing.Common"];
    [Fact]
    public async Task RealThreeCatalogOwnersReplayIntoShadowUsingFreshScopesWithoutChangingLiveOrOriginalOffsets()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid();
        var old = Message(tenant, company, "OLD", 1); var latest = Message(tenant, company, "NEW", 2);
        await using (var setup = f.Services.CreateAsyncScope())
        {
            var sp = setup.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            foreach (var owner in Owners) await Live(sp, owner, old);
            var serializer = sp.GetRequiredService<IEventSerializer>();
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(serializer.CreateEnvelope(latest, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
            db.Add(new ConsumerOffset { ConsumerName = "OriginalConsumerMustNotReset", LastProcessedSequenceNumber = 1 }); await db.SaveChangesAsync();
            await runtime.BeginAsync(op, tenant, generation, Owners.Select(Participant).ToArray());
            foreach (var owner in Owners) await runtime.PrepareStandbyAsync(op, owner, 1);
        }
        foreach (var owner in Owners)
        {
            var result = await f.Coordinator.ReplayLogBatchAsync(new(op, owner, tenant, generation, 1, 1, BatchSize: 1));
            Assert.Equal(1, result.AppliedGlobalThrough); Assert.Equal(1, result.AppliedEffects); Assert.False(result.HasMore); Assert.True(RebuildProofs.IsDigest(result.ProofDigest));
            var repeat = await f.Coordinator.ReplayLogBatchAsync(new(op, owner, tenant, generation, 1, 1, BatchSize: 1));
            Assert.Equal(result, repeat);
        }
        await using (var check = f.Services.CreateAsyncScope())
        {
            var sp = check.ServiceProvider; var db = sp.GetRequiredService<RootDb>();
            Assert.Equal("OLD", (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == ProjectionGenerations.Legacy)).Code);
            Assert.Equal("NEW", (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == generation)).Code);
            Assert.Equal("OLD", (await db.Set<PurchasingCatalogReference>().SingleAsync(x => x.GenerationId == ProjectionGenerations.Legacy)).Code);
            Assert.Equal("NEW", (await db.Set<PurchasingCatalogReference>().SingleAsync(x => x.GenerationId == generation)).Code);
            Assert.Equal("OLD", (await db.Set<ManufacturingScopeReference>().SingleAsync(x => x.GenerationId == ProjectionGenerations.Legacy)).Code);
            Assert.Equal("NEW", (await db.Set<ManufacturingScopeReference>().SingleAsync(x => x.GenerationId == generation)).Code);
            var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            Assert.Equal(ProjectionGenerations.Legacy, await runtime.CurrentGenerationAsync(tenant));
            using (await runtime.EnterCurrentEventAsync(Owners[0], tenant, company))
                Assert.Equal("OLD", (await sp.GetRequiredService<IModuleStore<InventoryCommonModule>>().Query<InventoryScopeReference>().SingleAsync()).Code);
            Assert.Equal(1, (await db.Set<ConsumerOffset>().SingleAsync(x => x.ConsumerName == "OriginalConsumerMustNotReset")).LastProcessedSequenceNumber);
            Assert.Equal(0, await db.Set<OutboxMessage>().CountAsync()); Assert.Equal(0, await db.Set<SetupEventReceipt>().CountAsync());
            Assert.Equal(6, await db.Set<ProjectionGenerationReceipt>().CountAsync());
        }
    }
    [Fact]
    public async Task RelevantPoisonRollsBackPriorEffectAndCursorWhileOtherTenantAndUnknownTypesOnlyAdvanceCursor()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid();
        await using (var setup = f.Services.CreateAsyncScope())
        {
            var sp = setup.ServiceProvider; var runtime = sp.GetRequiredService<ProjectionEpochRuntime>(); var storage = sp.GetRequiredService<IEventStoreStorage>(); var serializer = sp.GetRequiredService<IEventSerializer>();
            await runtime.BeginAsync(op, tenant, generation, [Participant(Owners[0])]); await runtime.PrepareStandbyAsync(op, Owners[0], 1);
            await storage.AppendEventAsync(serializer.CreateEnvelope(Message(Guid.NewGuid(), Guid.NewGuid(), "FOREIGN", 1), "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
            await storage.AppendEventAsync(new EventEnvelope { EventId = Guid.NewGuid(), EventName = "Unknown.Unsubscribed", EventVersion = 1, TypeName = "Unknown.EvilType, NeverLoadAssembly", Payload = [1], Timestamp = DateTimeOffset.UtcNow });
            await storage.AppendEventAsync(serializer.CreateEnvelope(Message(tenant, company, "VALID", 1), "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
            await storage.AppendEventAsync(serializer.CreateEnvelope(Message(tenant, company, "POISON", 2) with { Kind = "InvalidKind" }, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
        }
        var first = await f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 1, 4, BatchSize: 2));
        Assert.Equal(2, first.Cursor); Assert.Equal(0, first.AppliedEffects); Assert.True(first.HasMore);
        await Assert.ThrowsAnyAsync<Exception>(() => f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 1, 4, BatchSize: 2)));
        await using (var check = f.Services.CreateAsyncScope())
        {
            var db = check.ServiceProvider.GetRequiredService<RootDb>();
            Assert.Equal(2, (await db.Set<ProjectionReplayProgress>().SingleAsync()).Cursor);
            Assert.Empty(await db.Set<InventoryScopeReference>().Where(x => x.GenerationId == generation).ToArrayAsync());
            Assert.Empty(await db.Set<ProjectionGenerationReceipt>().ToArrayAsync());
        }
        var retry = await f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 1, 4, BatchSize: 1));
        Assert.Equal(3, retry.Cursor); Assert.Equal(1, retry.AppliedEffects);
        await using (var claim = f.Services.CreateAsyncScope()) await claim.ServiceProvider.GetRequiredService<ProjectionEpochRuntime>().PrepareStandbyAsync(op, Owners[0], 2);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 1, 4, BatchSize: 1)));
        await Assert.ThrowsAnyAsync<Exception>(() => f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 2, 4, BatchSize: 1)));
        await using (var check = f.Services.CreateAsyncScope())
        {
            var db = check.ServiceProvider.GetRequiredService<RootDb>(); Assert.Equal(3, (await db.Set<ProjectionReplayProgress>().SingleAsync()).Cursor);
            Assert.Single(await db.Set<ProjectionGenerationReceipt>().ToArrayAsync());
        }
    }
    [Fact]
    public async Task CompressedOversizeRelevantLogCannotLoadOrAdvanceReplayProgress()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid();
        await using (var setup = f.Services.CreateAsyncScope())
        {
            var sp = setup.ServiceProvider; var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            await runtime.BeginAsync(op, tenant, generation, [Participant(Owners[0])]); await runtime.PrepareStandbyAsync(op, Owners[0], 1);
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(new EventEnvelope
            { EventId = Guid.NewGuid(), EventName = "Erp.Finance.Common.ScopeReferenceChanged.V1", EventVersion = 1, TypeName = typeof(ScopeReferenceChangedV1).AssemblyQualifiedName!, Payload = new byte[ProjectionReplayCoordinator.MaximumPayloadBytes + 1], Timestamp = DateTimeOffset.UtcNow });
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 1, 1)));
        await using var check = f.Services.CreateAsyncScope(); var db = check.ServiceProvider.GetRequiredService<RootDb>();
        Assert.Empty(await db.Set<ProjectionReplayProgress>().ToArrayAsync()); Assert.Empty(await db.Set<ProjectionGenerationReceipt>().ToArrayAsync());
    }
    [Fact]
    public async Task ExpandedGzipRelevantLogCannotExecuteAnyProjectionOrPersistReplayCursor()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid();
        await using (var setup = f.Services.CreateAsyncScope())
        {
            var sp = setup.ServiceProvider; var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            await runtime.BeginAsync(op, tenant, generation, [Participant(Owners[0])]); await runtime.PrepareStandbyAsync(op, Owners[0], 1);
            var envelope = sp.GetRequiredService<IEventSerializer>().CreateEnvelope(Message(tenant, company, "COMPANY", 1) with { Name = new string('X', ProjectionReplayCoordinator.MaximumPayloadBytes + 1) }, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1);
            Assert.True(envelope.Payload.Length < ProjectionReplayCoordinator.MaximumPayloadBytes);
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(envelope);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.ReplayLogBatchAsync(new(op, Owners[0], tenant, generation, 1, 1)));
        await using var check = f.Services.CreateAsyncScope(); var db = check.ServiceProvider.GetRequiredService<RootDb>();
        Assert.Empty(await db.Set<ProjectionReplayProgress>().ToArrayAsync()); Assert.Empty(await db.Set<ProjectionGenerationReceipt>().ToArrayAsync()); Assert.Empty(await db.Set<InventoryScopeReference>().ToArrayAsync());
    }
    [Fact]
    public async Task ActualFinanceFrozenSourceDispatchesOnlySubscribedCatalogFactsAndPreservesMastersAndLive()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var currency = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid(); var exportId = Guid.NewGuid();
        FrozenExportSummary frozen;
        await using (var setup = f.Services.CreateAsyncScope())
        {
            var sp = setup.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            db.Add(new Tenant { Id = tenant, Code = "TENANT", Name = "Tenant", Version = 1, CreatedAt = DateTime.UtcNow });
            db.Add(new Currency { Id = currency, TenantId = tenant, Code = "USD", Name = "USD", Symbol = "$", Version = 2, CreatedAt = DateTime.UtcNow });
            db.Add(new Company { Id = company, TenantId = tenant, DefaultCurrencyId = currency, Code = "FROZENMASTER", Name = "Authoritative", Version = 3, CreatedAt = DateTime.UtcNow }); await db.SaveChangesAsync();
            await Live(sp, Owners[0], Message(tenant, company, "LIVE-OLD", 1));
            await runtime.BeginAsync(op, tenant, generation, [Participant(Owners[0]), new ProjectionParticipant("Finance.Common", RebuildProofs.Digest([]), 0, true)]);
            await runtime.PrepareStandbyAsync(op, Owners[0], 1); await runtime.PrepareStandbyAsync(op, "Finance.Common", 1);
            frozen = await sp.GetRequiredService<FrozenExportCoordinator>().FreezeAsync(new(op, exportId, tenant, "Finance.Common", generation, 1, 2));
        }
        Assert.Equal(3, frozen.FactCount);
        var first = await f.Coordinator.DispatchFrozenBatchAsync(new(op, Owners[0], tenant, generation, 1, exportId, ProjectionImportKind.AuthoritativeFrozen, 2));
        Assert.Equal(2, first.Cursor); Assert.Equal(0, first.AppliedEffects); Assert.True(first.HasMore);
        var last = await f.Coordinator.DispatchFrozenBatchAsync(new(op, Owners[0], tenant, generation, 1, exportId, ProjectionImportKind.AuthoritativeFrozen, 2));
        Assert.Equal(3, last.Cursor); Assert.Equal(1, last.AppliedEffects); Assert.False(last.HasMore);
        var repeat = await f.Coordinator.DispatchFrozenBatchAsync(new(op, Owners[0], tenant, generation, 1, exportId, ProjectionImportKind.AuthoritativeFrozen, 2)); Assert.Equal(last, repeat);
        await using (var check = f.Services.CreateAsyncScope())
        {
            var sp = check.ServiceProvider; var db = sp.GetRequiredService<RootDb>();
            Assert.Equal("LIVE-OLD", (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == ProjectionGenerations.Legacy)).Code);
            Assert.Equal("FROZENMASTER", (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == generation)).Code);
            Assert.Equal(3, (await db.Set<Company>().SingleAsync(x => x.Id == company)).Version);
            Assert.Equal(2, (await db.Set<Currency>().SingleAsync(x => x.Id == currency)).Version);
            Assert.Equal(1, (await db.Set<Tenant>().SingleAsync(x => x.Id == tenant)).Version);
            Assert.Empty(await db.Set<OutboxMessage>().ToArrayAsync()); Assert.Empty(await db.Set<SetupEventReceipt>().ToArrayAsync()); Assert.Empty(await db.Set<ConsumerOffset>().ToArrayAsync());
            Assert.Equal(ProjectionGenerations.Legacy, await sp.GetRequiredService<ProjectionEpochRuntime>().CurrentGenerationAsync(tenant));
            await sp.GetRequiredService<ProjectionEpochRuntime>().PrepareStandbyAsync(op, Owners[0], 2);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.DispatchFrozenBatchAsync(new(op, Owners[0], tenant, generation, 1, exportId, ProjectionImportKind.AuthoritativeFrozen, 2)));
        var recovered = await f.Coordinator.DispatchFrozenBatchAsync(new(op, Owners[0], tenant, generation, 2, exportId, ProjectionImportKind.AuthoritativeFrozen, 2)); Assert.Equal(last, recovered);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.DispatchFrozenBatchAsync(new(op, Owners[0], tenant, generation, 2, exportId, ProjectionImportKind.DerivedReconciliation, 2)));
    }
    private static ProjectionParticipant Participant(string owner) => new(owner, RebuildProofs.Digest([]), 1);
    private static ScopeReferenceChangedV1 Message(Guid tenant, Guid company, string code, long version) => new()
    { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Id = company, Version = version, Kind = "Company", Code = code, Name = code, IsActive = true };
    private static async Task Live(IServiceProvider sp, string owner, ScopeReferenceChangedV1 message)
    {
        var entry = sp.GetServices<ProjectionHandlerRegistration>().Distinct().Single(x => x.Owner == owner && x.Role == RebuildHandlerRole.Projection && x.EventType == typeof(ScopeReferenceChangedV1));
        var wrapper = typeof(ReliableHandler<,>).MakeGenericType(entry.EventType, entry.HandlerType); var handler = ActivatorUtilities.CreateInstance(sp, wrapper);
        await (Task)wrapper.GetMethod("HandleAsync")!.Invoke(handler, [message, CancellationToken.None])!;
    }
    public sealed class ReplayDb(DbContextOptions<RootDb> options) : RootDb(options)
    {
        protected override void OnModelCreating(ModelBuilder model) { base.OnModelCreating(model); model.AddProjectionReplayEntities(); }
    }
    private sealed class Fixture : IAsyncDisposable
    {
        public required SqliteConnection Keeper { get; init; }
        public required ServiceProvider Services { get; init; }
        public ProjectionReplayCoordinator Coordinator => new(Services.GetRequiredService<IServiceScopeFactory>());
        public static async Task<Fixture> Create()
        {
            var connectionString = "Data Source=ProjectionReplayTests_" + Guid.NewGuid().ToString("N") + ";Mode=Memory;Cache=Shared";
            var keeper = new SqliteConnection(connectionString); await keeper.OpenAsync();
            var services = new ServiceCollection(); services.AddLogging(); services.AddHttpContextAccessor();
            services.AddScoped<RootDb>(_ => new ReplayDb(new DbContextOptionsBuilder<RootDb>().UseSqlite(connectionString).Options));
            services.AddScoped(typeof(IModuleStore<>), typeof(ModuleStore<>));
            SetupComposition.AddSetupModules(services); services.AddProjectionEpochInfrastructure();
            services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<RootDb>()); services.AddEf10MessagingStorage<RootDb>();
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            await using var scope = provider.CreateAsyncScope(); await scope.ServiceProvider.GetRequiredService<RootDb>().Database.EnsureCreatedAsync();
            return new() { Keeper = keeper, Services = provider };
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); await Keeper.DisposeAsync(); }
    }
}
