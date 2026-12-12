using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Engines;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Anoi.ModuleMessenger.Transport.Abstractions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Finance.Common;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Real ROOT SQLite/native SDK handoff and ordinary delivery proofs only. NO rebuild/cutover capability assertion.</summary>
public sealed class RootDurableHandoffTransportTests
{
    private const string Owner = "Inventory.Common";
    [Fact]
    public async Task OnlyExactCommittedEnvelopeCanAcknowledgeDurableHandoffAndNativeInitializerIsReplacedAlone()
    {
        await using var f = await Fixture.Create(); var envelope = await f.Append(f.Message()); var transport = f.Services.GetRequiredService<IMessageTransport>();
        await transport.RouteEventAsync(envelope);
        foreach (var changed in new[] { envelope with { SequenceNumber = 0 }, envelope with { SequenceNumber = 999 }, envelope with { EventId = Guid.NewGuid() }, envelope with { EventName = "Forged" }, envelope with { EventVersion = 44 }, envelope with { TypeName = "Forged.Type" }, envelope with { Timestamp = envelope.Timestamp.AddTicks(1000) }, envelope with { Payload = [7] } })
            await Assert.ThrowsAsync<InvalidOperationException>(() => transport.RouteEventAsync(changed));
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Empty(await db.Set<InventoryScopeReference>().ToListAsync()); Assert.Empty(await db.Set<SetupEventReceipt>().ToListAsync()); Assert.Empty(await db.Set<ConsumerOffset>().ToListAsync());
        var hosted = f.Services.GetServices<IHostedService>().ToArray(); Assert.DoesNotContain(hosted, x => x is ErpMessagingInitializer); Assert.Contains(hosted, x => x is OutboxRelayWorker);
        Assert.Same(f.Driver, hosted.Single(x => x is RootDurableDeliveryDriver)); Assert.Same(f.Services.GetRequiredService<RootDurableHandoffTransport>(), transport);
    }
    [Fact]
    public async Task NativeRelayCompletesGenuineOutboxLeaseWhileConsumerFenceDefersAllOrdinaryEffects()
    {
        await using var f = await Fixture.Create(); var message = f.Message();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IModuleStore<FinanceCommonModule>>();
            await store.WriteAsync(async ct => { await store.PublishAsync(message, ct); return true; });
        }
        await f.Fence(message.TenantId);
        var relay = f.Services.GetRequiredService<OutboxRelayWorker>();
        await (Task)typeof(OutboxRelayWorker).GetMethod("ProcessBatchAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(relay, [CancellationToken.None])!;
        var health = await f.Driver.PumpOnceAsync(); Assert.Equal(RootConsumerDeliveryState.Fenced, health.Single().State); Assert.Equal(0, health.Single().AppliedThrough); Assert.Equal(1, health.Single().DurableHead);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>(); var outbox = await db.Set<OutboxMessage>().SingleAsync();
            Assert.True(outbox.IsPublished); Assert.False(outbox.IsDeadLetter); Assert.Null(outbox.LeaseOwner); Assert.Equal(0, outbox.RetryCount);
            Assert.Single(await db.Set<EventLog>().ToListAsync()); Assert.Empty(await db.Set<SetupEventReceipt>().ToListAsync()); Assert.Empty(await db.Set<InventoryScopeReference>().ToListAsync());
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>().GetLastProcessedOffsetAsync(Owner));
        }
        await f.ReleaseTestOwnedFence(); await f.Driver.PumpOnceAsync(); await f.Driver.PumpOnceAsync();
        await using (var scope = f.Services.CreateAsyncScope()) { var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>(); Assert.Single(await db.Set<InventoryScopeReference>().ToListAsync()); Assert.Single(await db.Set<SetupEventReceipt>().ToListAsync()); Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>().GetLastProcessedOffsetAsync(Owner)); }
    }
    [Fact]
    public async Task GlobalConsumerCannotSkipAnUnrelatedTenantFenceAndPeriodicRestartRecoversWithoutAnotherOutboxEvent()
    {
        await using var f = await Fixture.Create(); var a = f.Message(); var b = f.Message(); await f.Append(a); await f.Append(b); await f.Fence(a.TenantId);
        var health = await f.Driver.PumpOnceAsync(); Assert.Equal(0, health.Single().AppliedThrough); Assert.Equal(2, health.Single().DurableHead);
        await f.Driver.StartAsync(CancellationToken.None); await f.ReleaseTestOwnedFence();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((await f.Driver.ReadHealthAsync(deadline.Token)).Single().AppliedThrough != 2) await Task.Delay(25, deadline.Token);
        await f.Driver.StopAsync(CancellationToken.None);
        // A new driver has NO remembered wake/error state and resumes from actual durable offsets.
        var restarted = ActivatorUtilities.CreateInstance<RootDurableDeliveryDriver>(f.Services); try { await restarted.PumpOnceAsync(); }
        finally { restarted.Dispose(); }
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Equal(2, await db.Set<InventoryScopeReference>().CountAsync()); Assert.Equal(2, await db.Set<SetupEventReceipt>().CountAsync()); Assert.Empty(await db.Set<OutboxMessage>().ToListAsync());
    }
    [Fact]
    public async Task DurablePoisonIsAcceptedButNativeDeliveryStopsAtItsGapWithoutLaterEffectsOrReceipts()
    {
        await using var f = await Fixture.Create(); var bad = f.Message() with { Kind = "INVALID-SEMANTICS" }; var good = f.Message();
        var first = await f.Append(bad); var second = await f.Append(good); await f.Services.GetRequiredService<IMessageTransport>().RouteEventAsync(first); await f.Services.GetRequiredService<IMessageTransport>().RouteEventAsync(second);
        var health = (await f.Driver.PumpOnceAsync()).Single(); Assert.Equal(RootConsumerDeliveryState.Retrying, health.State); Assert.Equal("OrdinaryConsumerDeliveryFailed", health.SafeErrorCode); Assert.Equal(0, health.AppliedThrough); Assert.Equal(2, health.DurableHead);
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Empty(await db.Set<InventoryScopeReference>().ToListAsync()); Assert.Empty(await db.Set<SetupEventReceipt>().ToListAsync());
        await f.Driver.PumpOnceAsync(); Assert.Equal(0, (await f.Driver.ReadHealthAsync()).Single().AppliedThrough);
    }
    [Fact]
    public async Task ClosedNamedConsumersAndNativeStopAtFirstErrorAreMandatoryConfiguration()
    {
        await using var f = await Fixture.Create(); var scopes = f.Services.GetRequiredService<IServiceScopeFactory>();
        Assert.Throws<InvalidOperationException>(() => new RootDurableDeliveryDriver(scopes, new Anoi.ModuleMessenger.Core.MessagingRegistration(), Microsoft.Extensions.Options.Options.Create(new RootDurableDeliveryOptions()), Microsoft.Extensions.Options.Options.Create(new CatchUpOptions { StopOnError = true }), Microsoft.Extensions.Logging.Abstractions.NullLogger<RootDurableDeliveryDriver>.Instance));
        Assert.Throws<InvalidOperationException>(() => new RootDurableDeliveryDriver(scopes, f.Services.GetRequiredService<Anoi.ModuleMessenger.Core.MessagingRegistration>(), Microsoft.Extensions.Options.Options.Create(new RootDurableDeliveryOptions()), Microsoft.Extensions.Options.Options.Create(new CatchUpOptions { StopOnError = false }), Microsoft.Extensions.Logging.Abstractions.NullLogger<RootDurableDeliveryDriver>.Instance));
    }
    [Fact]
    public async Task DeletedInteriorGlobalLogRowCannotBeSkippedByNativeBatchOrApplyLaterEffects()
    {
        await using var f = await Fixture.Create(); await f.Append(f.Message()); await f.Driver.PumpOnceAsync();
        await f.Append(f.Message()); await f.Append(f.Message()); await f.Append(f.Message());
        await using (var scope = f.Services.CreateAsyncScope()) await scope.ServiceProvider.GetRequiredService<OberstoneDbContext>().Set<EventLog>().Where(x => x.SequenceNumber == 2).ExecuteDeleteAsync(); // TEST-OWNED corruption ONLY.
        var health = (await f.Driver.PumpOnceAsync()).Single(); Assert.Equal(RootConsumerDeliveryState.Retrying, health.State); Assert.Equal("LogIntegrityChanged", health.SafeErrorCode); Assert.Equal(1, health.AppliedThrough); Assert.Equal(4, health.DurableHead);
        await using var check = f.Services.CreateAsyncScope(); var db = check.ServiceProvider.GetRequiredService<OberstoneDbContext>(); Assert.Single(await db.Set<InventoryScopeReference>().ToListAsync()); Assert.Single(await db.Set<SetupEventReceipt>().ToListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => check.ServiceProvider.GetRequiredService<IEventStoreStorage>().GetEventsSinceAsync(1, 100));
    }
    [Fact]
    public async Task WrongPositionOrDeletedTailRejectsOldValidHandoffAndNeverPretendsConsumerCurrent()
    {
        await using var f = await Fixture.Create(); var first = await f.Append(f.Message()); await f.Append(f.Message()); await f.Append(f.Message()); await f.Append(f.Message());
        await using (var scope = f.Services.CreateAsyncScope()) await scope.ServiceProvider.GetRequiredService<OberstoneDbContext>().Set<EventLogPosition>().ExecuteUpdateAsync(s => s.SetProperty(x => x.LastSequenceNumber, 3L));
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Services.GetRequiredService<IMessageTransport>().RouteEventAsync(first));
        var health = (await f.Driver.PumpOnceAsync()).Single(); Assert.Equal("LogIntegrityChanged", health.SafeErrorCode); Assert.Equal(0, health.AppliedThrough);
        await using (var scope = f.Services.CreateAsyncScope()) { var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>(); await db.Set<EventLogPosition>().ExecuteUpdateAsync(s => s.SetProperty(x => x.LastSequenceNumber, 4L)); await db.Set<EventLog>().Where(x => x.SequenceNumber == 4).ExecuteDeleteAsync(); }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Services.GetRequiredService<IMessageTransport>().RouteEventAsync(first));
        health = (await f.Driver.PumpOnceAsync()).Single(); Assert.Equal(RootConsumerDeliveryState.Retrying, health.State); Assert.Equal("LogIntegrityChanged", health.SafeErrorCode);
        await using var check = f.Services.CreateAsyncScope(); Assert.Empty(await check.ServiceProvider.GetRequiredService<OberstoneDbContext>().Set<SetupEventReceipt>().ToListAsync());
    }
    [Fact]
    public async Task NativeOffsetRegressionAndHeadBelowAppliedOffsetRemainIntegrityErrorsWithoutRepeatedEffects()
    {
        await using var f = await Fixture.Create(); await f.Append(f.Message()); await f.Driver.PumpOnceAsync();
        await using (var scope = f.Services.CreateAsyncScope()) await scope.ServiceProvider.GetRequiredService<OberstoneDbContext>().Set<ConsumerOffset>().ExecuteUpdateAsync(s => s.SetProperty(x => x.LastProcessedSequenceNumber, 0L));
        var health = (await f.Driver.PumpOnceAsync()).Single(); Assert.Equal("LogIntegrityChanged", health.SafeErrorCode); Assert.Equal(0, health.AppliedThrough);
        await using (var scope = f.Services.CreateAsyncScope()) { var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>(); await db.Set<ConsumerOffset>().ExecuteUpdateAsync(s => s.SetProperty(x => x.LastProcessedSequenceNumber, 1L)); await db.Set<EventLogPosition>().ExecuteUpdateAsync(s => s.SetProperty(x => x.LastSequenceNumber, 0L)); await db.Set<EventLog>().ExecuteDeleteAsync(); }
        health = (await f.Driver.ReadHealthAsync()).Single(); Assert.Equal(RootConsumerDeliveryState.Retrying, health.State); Assert.Equal("LogIntegrityChanged", health.SafeErrorCode); Assert.Equal(1, health.AppliedThrough); Assert.Equal(0, health.DurableHead);
        await using var check = f.Services.CreateAsyncScope(); Assert.Single(await check.ServiceProvider.GetRequiredService<OberstoneDbContext>().Set<SetupEventReceipt>().ToListAsync());
    }
    private sealed class Fixture : IAsyncDisposable
    {
        public required SqliteConnection Keeper; public required ServiceProvider Services;
        public RootDurableDeliveryDriver Driver => Services.GetRequiredService<RootDurableDeliveryDriver>();
        public static async Task<Fixture> Create()
        {
            SQLitePCL.Batteries_V2.Init(); var cs = $"Data Source=handoff_{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Default Timeout=10"; var keeper = new SqliteConnection(cs); await keeper.OpenAsync();
            var services = new ServiceCollection().AddLogging(); services.AddHttpContextAccessor();
            services.AddScoped<OberstoneDbContext>(_ => new DeliveryDb(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(cs).Options));
            services.AddScoped(typeof(IModuleStore<>), typeof(ModuleStore<>)); services.AddScoped<InventoryScopeReferenceHandler>();
            services.AddProjectionEpochInfrastructure();
            services.AddReliableErpMessaging(config => { config.UseEntityFrameworkCore<OberstoneDbContext>(); config.RegisterHandler<ReliableHandler<ScopeReferenceChangedV1, InventoryScopeReferenceHandler>>(Owner); });
            Ef10MessagingStorageRegistration.AddEf10MessagingStorage<OberstoneDbContext>(services); // EXACT production EF10 adapter/native SDK schema, not broken pre-EF10 storage ABI.
            RootDurableDeliveryRegistration.AddRootDurableHandoffDelivery(services, x => x.PollIntervalMilliseconds = 25);
            var provider = services.BuildServiceProvider(); await using var scope = provider.CreateAsyncScope(); await scope.ServiceProvider.GetRequiredService<OberstoneDbContext>().Database.EnsureCreatedAsync();
            return new() { Keeper = keeper, Services = provider };
        }
        public ScopeReferenceChangedV1 Message() { var company = Guid.NewGuid(); return new() { EventId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = company, Id = company, Kind = "Company", IsActive = true, Code = "REAL", Name = "Real native delivery", Version = 3, Timestamp = DateTimeOffset.UtcNow }; }
        public async Task<EventEnvelope> Append(ScopeReferenceChangedV1 message)
        {
            await using var scope = Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var envelope = sp.GetRequiredService<IEventSerializer>().CreateEnvelope(message, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1);
            var seq = await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(envelope); return envelope with { SequenceNumber = seq };
        }
        public async Task Fence(Guid tenant)
        {
            await using var scope = Services.CreateAsyncScope(); var runtime = scope.ServiceProvider.GetRequiredService<ProjectionEpochRuntime>(); var op = Guid.NewGuid();
            await runtime.BeginAsync(op, tenant, Guid.NewGuid(), [new(Owner, RebuildProofs.Digest([]), 1)]); await runtime.PrepareStandbyAsync(op, Owner, 1); await runtime.FenceAsync(op, Owner, 1);
        }
        public async Task ReleaseTestOwnedFence()
        {
            // TEST-OWNED admission boundary only: this is NOT canonical preparation, pointer publication or rebuild release certification.
            await using var scope = Services.CreateAsyncScope(); await scope.ServiceProvider.GetRequiredService<OberstoneDbContext>().Set<ProjectionModuleEpoch>().ExecuteUpdateAsync(s => s.SetProperty(x => x.Fenced, false));
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); await Keeper.DisposeAsync(); }
    }
    private sealed class DeliveryDb(DbContextOptions<OberstoneDbContext> options) : OberstoneDbContext(options) { }
}
