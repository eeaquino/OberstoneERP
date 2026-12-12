extern alias erp;
using Root = erp::OberstoneERP.Infrastructure.Setup;
using RootDb = erp::OberstoneERP.OberstoneDbContext;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Engines;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Finance.Common;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Actual ROOT gates/store/package storage/serializer/relay against test-owned SQLite.
/// No fake owner hooks, exports, progress verifiers, epoch publication or whole rebuild success.</summary>
public sealed class ProjectionFenceDrainTests
{
    public sealed class FenceDb(DbContextOptions<RootDb> options) : RootDb(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            Root.ProjectionEpochModel.AddProjectionEpochRuntimeEntities(model);
            Root.FrozenExportModel.AddFrozenExportEntities(model);
            ProjectionFenceDrainModel.AddProjectionFenceDrainEntities(model);
            model.ApplyErpMessagingSchema();
            model.Entity<Currency>().Ignore(x => x.Tenant).Ignore(x => x.ExchangeRatesFrom).Ignore(x => x.ExchangeRatesTo).HasKey(x => x.Id);
            model.Entity<Currency>().Property(x => x.Version).IsConcurrencyToken();
        }
    }
    private sealed class Fixture(SqliteConnection anchor, ServiceProvider services) : IAsyncDisposable
    {
        public ServiceProvider Services { get; } = services;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid Operation { get; } = Guid.NewGuid();
        public Guid Generation { get; } = Guid.NewGuid();
        public ProjectionFenceDrainCoordinator Coordinator => new(Services.GetRequiredService<IServiceScopeFactory>());
        public static async Task<Fixture> Create(bool missingParticipant = false, bool missingGate = false)
        {
            var anchor = new SqliteConnection($"Data Source=fence-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False;Default Timeout=1");
            await anchor.OpenAsync();
            var services = new ServiceCollection().AddLogging();
            services.AddScoped<FenceDb>(_ => new(new DbContextOptionsBuilder<RootDb>().UseSqlite(anchor.ConnectionString).Options));
            services.AddScoped<RootDb>(sp => sp.GetRequiredService<FenceDb>());
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddScoped(typeof(IModuleStore<>), typeof(Root.ModuleStore<>));
            Root.SetupComposition.AddSetupModules(services);
            services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<FenceDb>());
            Root.Ef10MessagingStorageRegistration.AddEf10MessagingStorage<FenceDb>(services);
            Root.ProjectionRuntimeRegistration.AddProjectionEpochInfrastructure(services);
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var fixture = new Fixture(anchor, provider);
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>(); await db.Database.EnsureCreatedAsync();
            var participants = ProjectionFenceDrainCoordinator.RequiredParticipants(scope.ServiceProvider);
            var selected = missingParticipant ? participants.Take(11).ToArray() : participants.ToArray();
            var runtime = scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>();
            await runtime.BeginAsync(fixture.Operation, fixture.Tenant, fixture.Generation, selected);
            foreach (var participant in missingGate ? selected.Take(selected.Length - 1) : selected)
                await runtime.PrepareStandbyAsync(fixture.Operation, participant.Owner, 1);
            return fixture;
        }
        public BootstrapReferenceChangedV1 Fact(Guid? tenant = null) => new()
        { EventId = Guid.NewGuid(), TenantId = tenant ?? Tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Currency",
            Version = 9, Code = "USD", Name = "Dollar", IsActive = true, Timestamp = new DateTimeOffset(2025, 5, 6, 7, 8, 9, TimeSpan.Zero) };
        public async Task<BootstrapReferenceChangedV1> Publish(Guid? tenant = null)
        {
            var fact = Fact(tenant); await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
            await using var tx = await db.Database.BeginTransactionAsync();
            await scope.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(fact, new EfTransactionContext(tx));
            await tx.CommitAsync(); return fact;
        }
        public async Task Relay()
        {
            var worker = Services.GetServices<IHostedService>().OfType<OutboxRelayWorker>().Single();
            await (Task)typeof(OutboxRelayWorker).GetMethod("ProcessBatchAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(worker, [CancellationToken.None])!;
        }
        public async Task Claim(long claim)
        {
            await using var scope = Services.CreateAsyncScope();
            var runtime = scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>();
            foreach (var owner in Root.SetupComposition.Owners) await runtime.PrepareStandbyAsync(Operation, owner, claim);
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); await anchor.DisposeAsync(); }
    }

    [Fact]
    public async Task AllTwelveRealSourceGatesPrecedeQueueDrainAndActualRelayHeadCapture()
    {
        await using var f = await Fixture.Create();
        var fact = await f.Publish();
        var waiting = await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1);
        Assert.Equal(ProjectionFenceDrainState.WaitingOutbox, waiting.State); Assert.Null(waiting.Evidence); Assert.Equal(1, waiting.PendingRows);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
            var gates = await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync();
            Assert.Equal(12, gates.Length); Assert.All(gates, x => { Assert.True(x.Fenced); Assert.NotEqual(Guid.Empty, x.GateToken); Assert.Equal(-1, x.DrainedThrough); });
            Assert.Empty(await db.Set<ProjectionFenceDrainEvidence>().ToListAsync()); Assert.Empty(await db.Set<EventLog>().ToListAsync());
            var runtime = scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>();
            using (await runtime.EnterCurrentEventAsync("Finance.Common", f.Tenant, Guid.Empty))
            {
                var store = scope.ServiceProvider.GetRequiredService<IModuleStore<FinanceCommonModule>>(); var ran = false;
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.WriteAsync(async ct => { ran = true; await Task.CompletedTask; return true; }));
                Assert.False(ran); // The actual source-only owner is fenced before the callback, not given a dummy handler.
            }
        }
        await f.Relay();
        var drained = await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1);
        Assert.Equal(ProjectionFenceDrainState.Drained, drained.State); Assert.Equal(1, drained.Evidence!.LogHead);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
            Assert.All(await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => { Assert.True(x.Fenced); Assert.Equal(1, x.DrainedThrough); });
            var saved = await db.Set<ProjectionFenceDrainEvidence>().SingleAsync();
            Assert.Equal(drained.Evidence.BindingDigest, saved.BindingDigest); Assert.Equal(f.Generation, saved.NewGeneration);
            var log = await db.Set<EventLog>().SingleAsync(); Assert.Equal(fact.EventId, log.EventId);
            var original = scope.ServiceProvider.GetRequiredService<IEventSerializer>().DeserializePayload<BootstrapReferenceChangedV1>(log.Payload);
            Assert.Equal(fact, original); Assert.Single(await db.Set<OutboxMessage>().ToListAsync()); // Published, never deleted/reset.
            Assert.Empty(await db.Set<ConsumerOffset>().ToListAsync());
            var participants = ProjectionFenceDrainCoordinator.RequiredParticipants(scope.ServiceProvider);
            var finance = participants.Single(x => x.Owner == "Finance.Common"); Assert.True(finance.SourceOnly); Assert.Equal(0, finance.ProjectionHandlerCount);
            Assert.Equal(ProjectionGenerations.Legacy, await scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>().CurrentGenerationAsync(f.Tenant));
        }
    }

    [Theory]
    [InlineData("leased")][InlineData("poison")][InlineData("published-with-lease")]
    public async Task ActualPendingLeasedInflightAndPoisonRowsCannotCertifyDrain(string status)
    {
        await using var f = await Fixture.Create(); var fact = await f.Publish();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
            if (status == "poison") await db.Set<OutboxMessage>().Where(x => x.Id == fact.EventId).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeadLetter, true));
            else
            {
                Assert.Single(await scope.ServiceProvider.GetRequiredService<IOutboxStorage>().GetUnpublishedMessagesAsync(1, "actual-relay", TimeSpan.FromMinutes(2)));
                if (status == "published-with-lease") await db.Set<OutboxMessage>().Where(x => x.Id == fact.EventId).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsPublished, true));
            }
        }
        var result = await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1);
        Assert.Equal(ProjectionFenceDrainState.WaitingOutbox, result.State); Assert.Null(result.Evidence); Assert.Equal(1, result.PendingRows);
        await using var read = f.Services.CreateAsyncScope(); var context = read.ServiceProvider.GetRequiredService<FenceDb>();
        Assert.Empty(await context.Set<ProjectionFenceDrainEvidence>().ToListAsync());
        Assert.All(await context.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.Equal(-1, x.DrainedThrough));
    }

    [Fact]
    public async Task ActualLogCommitAloneDoesNotHideUnpublishedInflightOutbox()
    {
        await using var f = await Fixture.Create(); var fact = await f.Publish();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var leased = Assert.Single(await scope.ServiceProvider.GetRequiredService<IOutboxStorage>().GetUnpublishedMessagesAsync(1, "relay", TimeSpan.FromMinutes(2)));
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IEventStoreStorage>().AppendEventAsync(leased));
        }
        Assert.Equal(ProjectionFenceDrainState.WaitingOutbox, (await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1)).State);
        await using (var scope = f.Services.CreateAsyncScope()) await scope.ServiceProvider.GetRequiredService<IOutboxStorage>().MarkAsPublishedAsync(fact.EventId, "relay");
        Assert.Equal(1, (await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1)).Evidence!.LogHead);
    }

    [Fact]
    public async Task ForeignTenantKnownPublisherQueueDoesNotBecomeThisTenantsPendingCount()
    {
        await using var f = await Fixture.Create(); await f.Publish(Guid.NewGuid());
        var result = await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1);
        Assert.Equal(ProjectionFenceDrainState.Drained, result.State); Assert.Equal(0, result.PendingRows); Assert.Equal(1, result.ScannedRows); Assert.Equal(0, result.Evidence!.LogHead);
        await using var scope = f.Services.CreateAsyncScope(); Assert.False((await scope.ServiceProvider.GetRequiredService<FenceDb>().Set<OutboxMessage>().SingleAsync()).IsPublished);
    }

    [Theory]
    [InlineData("unknown-source")][InlineData("unknown-tenant")][InlineData("ambiguous-tenant")]
    [InlineData("oversize")][InlineData("gzip-bomb")][InlineData("depth")][InlineData("identity")]
    public async Task UnknownPoisonIdentityAndMetadataPayloadBoundsFailClosed(string mutation)
    {
        await using var f = await Fixture.Create(); var fact = await f.Publish();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>(); var row = await db.Set<OutboxMessage>().SingleAsync();
            row.Payload = mutation switch
            {
                "unknown-tenant" => Zip("{\"EventId\":\"" + fact.EventId + "\"}"),
                "ambiguous-tenant" => Zip("{\"EventId\":\"" + fact.EventId + "\",\"TenantId\":\"" + f.Tenant + "\",\"tenantid\":\"" + f.Tenant + "\"}"),
                "oversize" => new byte[ProjectionFenceDrainCoordinator.MaximumPayloadBytes + 1],
                "gzip-bomb" => Zip("{\"EventId\":\"" + fact.EventId + "\",\"TenantId\":\"" + f.Tenant + "\",\"Pad\":\"" + new string('X', ProjectionFenceDrainCoordinator.MaximumPayloadBytes + 1) + "\"}"),
                "depth" => Zip("{\"Deep\":" + string.Concat(Enumerable.Repeat("{\"x\":", 65)) + "0" + new string('}', 65) + "}"),
                "identity" => scope.ServiceProvider.GetRequiredService<IEventSerializer>().SerializePayload(fact with { EventId = Guid.NewGuid() }),
                _ => row.Payload
            };
            if (mutation == "unknown-source") row.TypeName = "Unknown.Foreign.Source, Unknown.Foreign.Contracts";
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAnyAsync<Exception>(() => f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1));
        await using var verify = f.Services.CreateAsyncScope(); var context = verify.ServiceProvider.GetRequiredService<FenceDb>();
        Assert.Empty(await context.Set<ProjectionFenceDrainEvidence>().ToListAsync());
        Assert.All(await context.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.Equal(-1, x.DrainedThrough));
    }

    [Fact]
    public async Task TruncatedMetadataScanNeverClaimsAnEmptyQueue()
    {
        await using var f = await Fixture.Create();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>(); var serializer = scope.ServiceProvider.GetRequiredService<IEventSerializer>();
            var template = f.Fact();
            foreach (var fact in Enumerable.Range(0, 1001).Select(_ => template with { EventId = Guid.NewGuid() }))
                db.Add(new OutboxMessage { Id = fact.EventId, EventName = "Erp.Finance.Common.BootstrapReferenceChanged.V1", EventVersion = 1,
                    TypeName = typeof(BootstrapReferenceChangedV1).AssemblyQualifiedName!, Payload = serializer.SerializePayload(fact), CreatedAt = fact.Timestamp });
            await db.SaveChangesAsync();
        }
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1));
        Assert.Equal("DrainScanLimitExceeded", error.Message);
    }

    [Theory]
    [InlineData(true, false)][InlineData(false, true)]
    public async Task MissingActualParticipantOrPreparedClaimCannotFencePartialOwnersAndCapture(bool participant, bool gate)
    {
        await using var f = await Fixture.Create(participant, gate);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1));
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
        Assert.Empty(await db.Set<ProjectionFenceDrainEvidence>().ToListAsync());
        Assert.All(await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.False(x.Fenced));
    }

    [Fact]
    public async Task RestartAndNewClaimReuseImmutableInitialHeadDespiteUnrelatedSeventySevenEvents()
    {
        await using var f = await Fixture.Create();
        var initial = (await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1)).Evidence!;
        Assert.Equal(0, initial.LogHead);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var events = scope.ServiceProvider.GetRequiredService<IEventStoreStorage>();
            for (var i = 0; i < 77; i++) await events.AppendEventAsync(new EventEnvelope { EventId = Guid.NewGuid(), EventName = "Unrelated", EventVersion = 1, TypeName = "Other.Contract", Payload = Zip("{}"), Timestamp = DateTimeOffset.UtcNow });
        }
        await f.Claim(2);
        var resumed = (await new ProjectionFenceDrainCoordinator(f.Services.GetRequiredService<IServiceScopeFactory>()).FenceAllAndDrainAsync(f.Operation, 2)).Evidence!;
        Assert.Equal(initial.BindingDigest, resumed.BindingDigest); Assert.Equal(initial.GatesJson, resumed.GatesJson); Assert.Equal(0, resumed.LogHead); Assert.Equal(1, resumed.CreationClaim);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1));
        await using var verify = f.Services.CreateAsyncScope(); var db = verify.ServiceProvider.GetRequiredService<FenceDb>();
        Assert.Equal(77, await db.Set<EventLog>().CountAsync()); Assert.Equal(77, (await db.Set<EventLogPosition>().SingleAsync()).LastSequenceNumber);
        Assert.All(await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => { Assert.Equal(2, x.GreatestClaim); Assert.True(x.Fenced); Assert.Equal(0, x.DrainedThrough); });
    }

    [Theory]
    [InlineData("token")][InlineData("evidence")][InlineData("participant")]
    public async Task AlteredPinnedTokenManifestOrEvidenceCannotBeReused(string mutation)
    {
        await using var f = await Fixture.Create(); await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
            if (mutation == "token") (await db.Set<Root.ProjectionModuleEpoch>().FirstAsync()).GateToken = Guid.NewGuid();
            if (mutation == "evidence") (await db.Set<ProjectionFenceDrainEvidence>().SingleAsync()).LogHead = 77;
            if (mutation == "participant")
            {
                var op = await db.Set<Root.ProjectionEpochOperation>().SingleAsync();
                var participants = JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson)!;
                participants[0] = participants[0] with { ManifestHash = RebuildProofs.Digest([1]) }; op.ParticipantsJson = JsonSerializer.Serialize(participants);
            }
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1));
    }

    [Fact]
    public async Task SourceWriteTransactionCommitsQueueBeforeFencesCanCertifyAndNeverChangesSourceVersion()
    {
        await using var f = await Fixture.Create();
        await using var writer = f.Services.CreateAsyncScope(); var runtime = writer.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>();
        using var execution = await runtime.EnterCurrentEventAsync("Finance.Common", f.Tenant, Guid.Empty);
        var store = writer.ServiceProvider.GetRequiredService<IModuleStore<FinanceCommonModule>>();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var commit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fact = f.Fact();
        var write = store.WriteAsync(async ct =>
        {
            store.Add(new Currency { Id = fact.Id, TenantId = f.Tenant, Version = 9, Code = "USD", Name = "Dollar" });
            await store.PublishAsync(fact, ct); ready.SetResult(); await commit.Task; return true;
        });
        await ready.Task;
        try { await Assert.ThrowsAsync<SqliteException>(() => f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1)); }
        finally { commit.TrySetResult(); await write; }
        var waiting = await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1); Assert.Equal(ProjectionFenceDrainState.WaitingOutbox, waiting.State);
        await f.Relay(); Assert.Equal(1, (await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1)).Evidence!.LogHead);
        await using var verify = f.Services.CreateAsyncScope(); var db = verify.ServiceProvider.GetRequiredService<FenceDb>();
        Assert.Equal(9, (await db.Set<Currency>().SingleAsync()).Version); Assert.Equal(1, await db.Set<OutboxMessage>().CountAsync()); Assert.Empty(await db.Set<ConsumerOffset>().ToListAsync());
    }

    [Fact]
    public async Task FinalCaptureCannotInventEpochPublicationOrReleaseFences()
    {
        await using var f = await Fixture.Create(); await f.Coordinator.FenceAllAndDrainAsync(f.Operation, 1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Coordinator.CaptureFinalHeadAsync(f.Operation, 1));
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<FenceDb>();
        Assert.All(await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.True(x.Fenced));
        Assert.Single(await db.Set<ProjectionFenceDrainEvidence>().ToListAsync()); Assert.False((await db.Set<Root.ProjectionEpochOperation>().SingleAsync()).Published);
    }

    private static byte[] Zip(string json)
    {
        using var bytes = new MemoryStream(); using (var gzip = new GZipStream(bytes, CompressionLevel.Fastest, true)) gzip.Write(Encoding.UTF8.GetBytes(json));
        return bytes.ToArray();
    }
}
