extern alias erp;
using TestRootDb = erp::OberstoneERP.OberstoneDbContext;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Infrastructure.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>TEST-OWNED fake owner infrastructure proofs, NOT acceptance of real owner exporters/backfill.</summary>
public sealed class ProjectionEpochRuntimeTests
{
    private static readonly string Owner = typeof(ProjectionEpochRuntimeTests).Assembly.GetName().Name!;
    private static readonly string EmptyDigest = RebuildProofs.Digest([]);
    [Fact]
    public void CompositionDeduplicatesIdenticalRolesButRejectsConflictingRoles()
    {
        var registration = new ProjectionHandlerRegistration(typeof(ProjectionWriter), typeof(ProbeEvent), Owner, RebuildHandlerRole.Projection);
        var services = new ServiceCollection();
        services.AddSingleton(registration); services.AddSingleton(registration);
        services.AddProjectionEpochInfrastructure();
        using var provider = services.BuildServiceProvider();
        Assert.Equal(registration, provider.GetRequiredService<IProjectionHandlerRegistry>().Find(typeof(ProjectionWriter), typeof(ProbeEvent)));
        var conflicting = new ServiceCollection();
        conflicting.AddSingleton(registration);
        conflicting.AddSingleton(registration with { Role = RebuildHandlerRole.Command });
        conflicting.AddProjectionEpochInfrastructure();
        using var conflictingProvider = conflicting.BuildServiceProvider();
        Assert.Throws<InvalidOperationException>(() => conflictingProvider.GetRequiredService<IProjectionHandlerRegistry>());
    }
    [Fact]
    public async Task TrustedGlobalCurrentEventAllowsSameTenantCompanyInvalidationsOnly()
    {
        await using var fixture = await Fixture.Create();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        using (await fixture.Runtime.EnterCurrentEventAsync(Owner, tenant, Guid.Empty))
        {
            Assert.True(fixture.Runtime.Current!.AllCompanies);
            Assert.Equal(tenant, fixture.Runtime.Current.TenantId);
            Assert.Equal(ProjectionGenerations.Legacy, fixture.Runtime.Current.GenerationId);
        }
        Assert.Null(fixture.Runtime.Current);
        using (await fixture.Runtime.EnterCurrentEventAsync(Owner, tenant, company))
        {
            Assert.False(fixture.Runtime.Current!.AllCompanies);
            Assert.Equal(company, fixture.Runtime.Current.CompanyId);
        }
        Assert.Null(fixture.Runtime.Current);
    }
    [Fact]
    public async Task ProjectionCompositeKeyAllowsSameIdentityAcrossEpochsAndCompanies()
    {
        await using var fixture = await Fixture.Create();
        var tenant = Guid.NewGuid(); var id = Guid.NewGuid(); var next = Guid.NewGuid();
        fixture.Db.AddRange(new ProbeProjection { Id = id, TenantId = tenant },
            new ProbeProjection { Id = id, TenantId = tenant, GenerationId = next },
            new ProbeProjection { Id = id, TenantId = tenant, CompanyId = Guid.NewGuid() });
        await fixture.Db.SaveChangesAsync();
        Assert.Equal(3, await fixture.Db.Set<ProbeProjection>().CountAsync());
        Assert.Equal(ProjectionGenerations.Legacy, new ProbeProjection().GenerationId);
        Assert.NotEqual(Guid.Empty, ProjectionGenerations.Legacy);
        Assert.Equal(new[] { "TenantId", "CompanyId", "GenerationId", "Id" }, fixture.Db.Model.FindEntityType(typeof(ProbeProjection))!.FindPrimaryKey()!.Properties.Select(x => x.Name));
        Assert.Equal(new[] { "Id" }, fixture.Db.Model.FindEntityType(typeof(ProbeSource))!.FindPrimaryKey()!.Properties.Select(x => x.Name));
    }
    [Fact]
    public async Task DurableClaimsFenceStaleWorkersAndMissingVerifierCannotPrepare()
    {
        await using var fixture = await Fixture.Create();
        var tenant = Guid.NewGuid(); var operation = Guid.NewGuid(); var generation = Guid.NewGuid();
        await fixture.Runtime.BeginAsync(operation, tenant, generation, [Participant(Owner)]);
        await fixture.Runtime.PrepareStandbyAsync(operation, Owner, 1);
        await fixture.Runtime.PrepareStandbyAsync(operation, Owner, 2);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Runtime.EnterStandbyAsync(operation, Owner, Guid.Empty, 1));
        var token = await fixture.Runtime.FenceAsync(operation, Owner, 2);
        await using (var tx = await fixture.Db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
            await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Runtime.GuardWriteAsync(Owner, tenant));
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Runtime.MarkPreparedAsync(operation, Owner, 2, token, 0, EmptyDigest));
        Assert.Equal(ProjectionGenerations.Legacy, await fixture.Runtime.CurrentGenerationAsync(tenant));
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Runtime.PublishTenantEpochAsync(operation, 0));
    }
    [Fact]
    public async Task FrozenExportHasRealBoundedImmutableFactsAndMissingExporterIsUnsupported()
    {
        await using var fixture = await Fixture.Create();
        var tenant = Guid.NewGuid(); var operation = Guid.NewGuid(); var generation = Guid.NewGuid(); var exportId = Guid.NewGuid();
        await fixture.Runtime.BeginAsync(operation, tenant, generation, [Participant(Owner)]);
        await fixture.Runtime.PrepareStandbyAsync(operation, Owner, 1);
        fixture.Db.AddRange(Enumerable.Range(1, 3).Select(x => new ProbeSource { Id = Guid.NewGuid(), TenantId = tenant, Version = x, Value = "source-" + x }));
        await fixture.Db.SaveChangesAsync();
        var exporter = new ProbeExporter(fixture.Db);
        var coordinator = Coordinator(fixture, exporter);
        var request = new FrozenExportRequest(operation, exportId, tenant, Owner, generation, 1, 2);
        var summary = await coordinator.FreezeAsync(request);
        Assert.Equal(3, summary.FactCount); Assert.Equal(2, summary.ChunkCount); Assert.True(RebuildProofs.IsDigest(summary.Digest));
        Assert.Equal(summary, await coordinator.FreezeAsync(request));
        var first = await coordinator.ReadChunkAsync(exportId, tenant, Owner, 0);
        Assert.Equal(2, first.Facts.Count); Assert.False(first.Complete);
        var serializer = CreateSerializer();
        foreach (var fact in first.Facts)
        {
            var actual = serializer.DeserializePayload<ProbeEvent>(fact.Payload);
            Assert.Equal(tenant, actual.TenantId); Assert.Equal(fact.EventId, actual.EventId);
            Assert.Equal(FrozenReferenceIdentity.EventId(exportId, Owner, fact.SourceKey, fact.SourceVersion, fact.ContractName), actual.EventId);
            Assert.StartsWith("source-", actual.Value);
        }
        fixture.Db.Add(new ProbeSource { Id = Guid.NewGuid(), TenantId = tenant, Value = "later" }); await fixture.Db.SaveChangesAsync();
        Assert.Equal(summary, await coordinator.FreezeAsync(request)); // New master is not copied into a sealed export.
        await fixture.Runtime.PrepareStandbyAsync(operation, Owner, 2);
        Assert.Equal(summary, await coordinator.FreezeAsync(request with { ClaimNumber = 2 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.FreezeAsync(request)); // Old worker is fenced, immutable export is reused.
        Assert.Single((await coordinator.ReadChunkAsync(exportId, tenant, Owner, 1)).Facts);
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.ReadChunkAsync(exportId, tenant, Owner, 9));
        var missing = new FrozenExportCoordinator(fixture.Db, fixture.Runtime, serializer, new FrozenContractRegistry([typeof(ProbeEvent)]), []);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => missing.FreezeAsync(request with { ExportId = Guid.NewGuid() }));
        Assert.Equal("MissingFrozenExporter", ex.Message);
    }
    [Fact]
    public async Task SingleTenantPointerPublishesOnlyAfterEveryDurablePreparedOwner()
    {
        await using var fixture = await Fixture.Create();
        var tenant = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid(); var secondOwner = Owner + ".Second";
        var verifier = new ProbeVerifier(Owner, fixture.Db); var second = new ProbeVerifier(secondOwner, fixture.Db);
        var factoryCalls = 0;
        var runtime = new ProjectionEpochRuntime(fixture.Db, verifierFactory: () => { factoryCalls++; return new IProjectionGenerationVerifier[] { verifier, second }; });
        Assert.Equal(0, factoryCalls); // Owner verifiers can depend on ModuleStore without a constructor DI cycle.
        fixture.Runtime = runtime;
        await runtime.BeginAsync(op, tenant, generation, [Participant(Owner), new ProjectionParticipant(secondOwner, EmptyDigest, 0, true)]);
        foreach (var name in new[] { Owner, secondOwner }) await runtime.PrepareStandbyAsync(op, name, 1);
        var token = await runtime.FenceAsync(op, Owner, 1);
        await Coordinator(fixture, new ProbeExporter(fixture.Db)).DrainAsync(op, Owner, 1, token, tenant);
        await runtime.MarkPreparedAsync(op, Owner, 1, token, 0, EmptyDigest);
        Assert.Equal(1, factoryCalls);
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.PublishTenantEpochAsync(op, 0));
        Assert.Equal(ProjectionGenerations.Legacy, await runtime.CurrentGenerationAsync(tenant));
        var secondToken = await runtime.FenceAsync(op, secondOwner, 1);
        // Explicit source-only TEST participant emits no contracts; no dummy projection handler is registered.
        var secondCoordinator = new FrozenExportCoordinator(fixture.Db, runtime, CreateSerializer(),
            new FrozenContractRegistry([typeof(ProbeEvent)]), [new EmptyExporter(secondOwner)]);
        await secondCoordinator.DrainAsync(op, secondOwner, 1, secondToken, tenant);
        await runtime.MarkPreparedAsync(op, secondOwner, 1, secondToken, 0, EmptyDigest);
        await runtime.PublishTenantEpochAsync(op, 0);
        Assert.Equal(generation, await runtime.CurrentGenerationAsync(tenant));
        Assert.True(await fixture.Db.Set<ProjectionModuleEpoch>().AllAsync(x => x.Fenced));
        await runtime.ReleaseAsync(op, Owner, 1, token);
        Assert.False((await fixture.Db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.Owner == Owner)).Fenced);
        Assert.True((await fixture.Db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.Owner == secondOwner)).Fenced);
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterStandbyAsync(op, Owner, Guid.Empty, 1));
    }
    [Fact]
    public async Task StoreSelectsLivePointerOrFixedStandbyAndRejectsEveryBusinessWriteAndPublish()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var operation = Guid.NewGuid(); var next = Guid.NewGuid(); var id = Guid.NewGuid();
        await f.Runtime.BeginAsync(operation, tenant, next, [Participant(Owner)]);
        await f.Runtime.PrepareStandbyAsync(operation, Owner, 1);
        f.Db.AddRange(new ProbeProjection { Id = id, TenantId = tenant, Value = "old" },
            new ProbeProjection { Id = id, TenantId = tenant, GenerationId = next, Value = "new" },
            new ProbeSource { Id = Guid.NewGuid(), TenantId = tenant, Value = "master" });
        await f.Db.SaveChangesAsync();
        var store = new ModuleStore<TestOwner>(f.Db, null!, new HttpContextAccessor(), f.Runtime);
        using (await f.Runtime.EnterCurrentEventAsync(Owner, tenant, Guid.Empty))
            Assert.Equal("old", (await store.Query<ProbeProjection>().SingleAsync()).Value);
        using (await f.Runtime.EnterStandbyAsync(operation, Owner, Guid.Empty, 1))
        {
            Assert.Equal("new", (await store.Query<ProbeProjection>().SingleAsync()).Value);
            Assert.Equal("master", (await store.Query<ProbeSource>().SingleAsync()).Value); // Source reads do not acquire fake epochs.
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.WriteAsync(async ct =>
            { store.Add(new ProbeSource { Id = Guid.NewGuid(), TenantId = tenant, Value = "forbidden" }); await Task.CompletedTask; return true; }));
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.WriteAsync(async ct =>
            { await store.PublishAsync(new ProbeEvent { TenantId = tenant }, ct); return true; }));
            await store.WriteAsync(async ct =>
            { store.Add(new ProbeProjection { Id = Guid.NewGuid(), TenantId = tenant, Value = "standby-added" }); await Task.CompletedTask; return true; });
        }
        Assert.Equal(1, await f.Db.Set<ProbeSource>().CountAsync());
        Assert.Equal(2, await f.Db.Set<ProbeProjection>().CountAsync(x => x.GenerationId == next));
        using (await f.Runtime.EnterDerivedExportAsync(operation, Owner, 1))
        {
            Assert.Equal(2, await store.Query<ProbeProjection>().CountAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.WriteAsync(async ct => { await Task.CompletedTask; return true; }));
        }
    }
    [Fact]
    public async Task ProjectionReceiptsReapplyOncePerGenerationWhilePayloadIdentityAndCommandsRemainStable()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var operation = Guid.NewGuid(); var next = Guid.NewGuid();
        var store = new ModuleStore<TestOwner>(f.Db, null!, new HttpContextAccessor(), f.Runtime);
        var projectionInner = new ProjectionWriter(store);
        var registry = new ProjectionHandlerRegistry([new(typeof(ProjectionWriter), typeof(ProbeEvent), Owner, RebuildHandlerRole.Projection),
            new(typeof(CommandWriter), typeof(ProbeEvent), Owner, RebuildHandlerRole.Command)]);
        var projection = new ReliableHandler<ProbeEvent, ProjectionWriter>(projectionInner, f.Db, f.Runtime, registry);
        var message = new ProbeEvent { TenantId = tenant, Value = "same-fact" };
        await projection.HandleAsync(message); await projection.HandleAsync(message);
        Assert.Equal(1, projectionInner.Calls);
        await f.Runtime.BeginAsync(operation, tenant, next, [Participant(Owner)]); await f.Runtime.PrepareStandbyAsync(operation, Owner, 1);
        using (await f.Runtime.EnterStandbyAsync(operation, Owner, Guid.Empty, 1))
        { await projection.HandleAsync(message); await projection.HandleAsync(message); }
        Assert.Equal(2, projectionInner.Calls);
        Assert.Equal(2, await f.Db.Set<ProjectionGenerationReceipt>().CountAsync());
        Assert.Empty(await f.Db.Set<SetupEventReceipt>().ToArrayAsync());
        using (await f.Runtime.EnterStandbyAsync(operation, Owner, Guid.Empty, 1))
            await Assert.ThrowsAsync<InvalidOperationException>(() => projection.HandleAsync(message with { Value = "altered" }));
        var commandInner = new CommandWriter(); var command = new ReliableHandler<ProbeEvent, CommandWriter>(commandInner, f.Db, f.Runtime, registry);
        await command.HandleAsync(message); await command.HandleAsync(message);
        Assert.Equal(1, commandInner.Calls); Assert.Single(await f.Db.Set<SetupEventReceipt>().ToArrayAsync());
        using (await f.Runtime.EnterStandbyAsync(operation, Owner, Guid.Empty, 1))
            await Assert.ThrowsAsync<InvalidOperationException>(() => command.HandleAsync(message));
        Assert.Equal(1, commandInner.Calls);
    }
    [Fact]
    public async Task TrustedStandbyCannotReassignOriginalScopeOrGenerationBeforeFlush()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var op = Guid.NewGuid(); var next = Guid.NewGuid();
        await f.Runtime.BeginAsync(op, tenant, next, [Participant(Owner)]); await f.Runtime.PrepareStandbyAsync(op, Owner, 1);
        var foreign = new ProbeProjection { Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), GenerationId = next };
        f.Db.Add(foreign); await f.Db.SaveChangesAsync();
        var original = foreign.TenantId;
        var store = new ModuleStore<TestOwner>(f.Db, null!, new HttpContextAccessor(), f.Runtime);
        using (await f.Runtime.EnterStandbyAsync(op, Owner, Guid.Empty, 1))
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => store.WriteAsync(async ct =>
            { foreign.TenantId = tenant; await store.SaveChangesAsync(ct); return true; }));
        Assert.Equal(original, (await f.Db.Set<ProbeProjection>().SingleAsync()).TenantId);
    }
    [Fact]
    public async Task DrainScanLimitNeverBecomesAFalseDurableDrainProof()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var op = Guid.NewGuid(); var generation = Guid.NewGuid();
        await f.Runtime.BeginAsync(op, tenant, generation, [Participant(Owner)]); await f.Runtime.PrepareStandbyAsync(op, Owner, 1);
        var token = await f.Runtime.FenceAsync(op, Owner, 1);
        f.Db.AddRange(Enumerable.Range(0, 1001).Select(_ => new Anoi.ModuleMessenger.EntityFrameworkCore.Entities.OutboxMessage
        { Id = Guid.NewGuid(), TypeName = typeof(ProbeEvent).FullName!, Payload = [1], EventName = "TestOwned.Probe", EventVersion = 1, CreatedAt = DateTimeOffset.UtcNow }));
        await f.Db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Coordinator(f, new ProbeExporter(f.Db)).DrainAsync(op, Owner, 1, token, tenant));
        Assert.Equal("DrainScanLimitExceeded", error.Message);
        Assert.Equal(-1, (await f.Db.Set<ProjectionModuleEpoch>().SingleAsync()).DrainedThrough);
    }
    [Fact]
    public async Task SealedAuthoritativeImportValidatesBeforeEffectAndRetriesImmutableSameVersion()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var op = Guid.NewGuid(); var gen = Guid.NewGuid(); var source = Guid.NewGuid();
        await f.Runtime.BeginAsync(op, tenant, gen, [Participant(Owner)]); await f.Runtime.PrepareStandbyAsync(op, Owner, 1);
        f.Db.Add(new ProbeSource { Id = source, TenantId = tenant, Version = 7, Value = "authoritative" });
        f.Db.AddRange(new ProbeProjection { Id = source, TenantId = tenant, GenerationId = gen, SourceVersion = 7, Value = "old-derived" },
            new ProbeProjection { Id = source, TenantId = tenant, SourceVersion = 7, Value = "live-preserved" }); await f.Db.SaveChangesAsync();
        var coordinator = Coordinator(f, new ProbeExporter(f.Db)); var exportId = Guid.NewGuid(); var request = new FrozenExportRequest(op, exportId, tenant, Owner, gen, 1);
        var summary = await coordinator.FreezeAsync(request); var saved = (await coordinator.ReadChunkAsync(exportId, tenant, Owner, 0)).Facts.Single();
        var message = CreateSerializer().DeserializePayload<ProbeEvent>(saved.Payload);
        var store = new ModuleStore<TestOwner>(f.Db, null!, new HttpContextAccessor(), f.Runtime); var writer = new FacetWriter(store, f.Runtime);
        var registry = new ProjectionHandlerRegistry([new(typeof(FacetWriter), typeof(ProbeEvent), Owner, RebuildHandlerRole.Projection)]);
        var handler = new ReliableHandler<ProbeEvent, FacetWriter>(writer, f.Db, f.Runtime, registry);
        using (await f.Runtime.EnterStandbyAsync(op, Owner, Guid.Empty, 1))
        {
            Assert.Null(f.Runtime.Current!.Import); await handler.HandleAsync(message with { EventId = Guid.NewGuid() });
            Assert.Equal("old-derived", (await store.Query<ProbeProjection>().SingleAsync()).Value);
        }
        using (await coordinator.EnterAuthoritativeImportAsync(op, Owner, 1, exportId, 0))
        {
            Assert.Equal(ProjectionImportKind.AuthoritativeFrozen, f.Runtime.Current!.Import!.Kind);
            Assert.Equal(Owner, f.Runtime.Current.Import.SourceOwner); Assert.Equal(gen, f.Runtime.Current.GenerationId);
            await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(message with { Value = "tampered" }));
            await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(message with { EventId = Guid.NewGuid() }));
            await handler.HandleAsync(message); await handler.HandleAsync(message);
            Assert.Equal("authoritative", (await store.Query<ProbeProjection>().SingleAsync()).Value);
        }
        Assert.Null(f.Runtime.Current); await f.Runtime.PrepareStandbyAsync(op, Owner, 2);
        Assert.Equal(summary, await coordinator.FreezeAsync(request with { ClaimNumber = 2 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.EnterAuthoritativeImportAsync(op, Owner, 1, exportId, 0));
        using (await coordinator.EnterAuthoritativeImportAsync(op, Owner, 2, exportId, 0)) await handler.HandleAsync(message);
        Assert.Equal(1, writer.Applied);
        using (await f.Runtime.EnterCurrentEventAsync(Owner, tenant, Guid.Empty))
        {
            Assert.Null(f.Runtime.Current!.Import);
            await handler.HandleAsync(message with { EventId = Guid.NewGuid(), Value = "live-force-denied" });
            Assert.Equal("live-preserved", (await store.Query<ProbeProjection>().SingleAsync()).Value);
        }
    }
    [Fact]
    public async Task SeparateDerivedSnapshotReadsStandbyReadonlyAndCannotMasqueradeAsAuthoritative()
    {
        await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var op = Guid.NewGuid(); var gen = Guid.NewGuid(); var source = Guid.NewGuid();
        await f.Runtime.BeginAsync(op, tenant, gen, [Participant(Owner)]); await f.Runtime.PrepareStandbyAsync(op, Owner, 1);
        f.Db.Add(new ProbeSource { Id = source, TenantId = tenant, CompanyId = company, Value = "master" });
        f.Db.AddRange(new ProbeProjection { Id = source, TenantId = tenant, CompanyId = company, Value = "OLD", SourceVersion = 4 },
            new ProbeProjection { Id = source, TenantId = tenant, CompanyId = company, GenerationId = gen, Value = "NEW", SourceVersion = 4 }); await f.Db.SaveChangesAsync();
        var store = new ModuleStore<TestOwner>(f.Db, null!, new HttpContextAccessor(), f.Runtime); var derived = new ProbeDerivedExporter(store, f.Runtime);
        var coordinator = new FrozenExportCoordinator(f.Db, f.Runtime, CreateSerializer(), new FrozenContractRegistry([typeof(ProbeEvent)]), [new ProbeExporter(f.Db)], [derived]);
        var sourceId = Guid.NewGuid(); var derivedId = Guid.NewGuid();
        await coordinator.FreezeAsync(new(op, sourceId, tenant, Owner, gen, 1)); await coordinator.FreezeDerivedAsync(new(op, derivedId, tenant, Owner, gen, 1));
        Assert.True(derived.WriteRejected); Assert.True(derived.PublishRejected);
        var fact = (await coordinator.ReadChunkAsync(derivedId, tenant, Owner, 0)).Facts.Single();
        Assert.Equal("derived:NEW", CreateSerializer().DeserializePayload<ProbeEvent>(fact.Payload).Value);
        Assert.Equal("master", (await f.Db.Set<ProbeSource>().SingleAsync()).Value);
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.EnterAuthoritativeImportAsync(op, Owner, 1, derivedId, 0));
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.EnterDerivedImportAsync(op, Owner, 1, sourceId, 0));
        using (await coordinator.EnterDerivedImportAsync(op, Owner, 1, derivedId, 0)) Assert.Equal(ProjectionImportKind.DerivedReconciliation, f.Runtime.Current!.Import!.Kind);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Coordinator(f, new ProbeExporter(f.Db)).FreezeDerivedAsync(new(op, Guid.NewGuid(), tenant, Owner, gen, 1)));
        Assert.Equal("MissingDerivedFrozenExporter", ex.Message);
    }
    [Fact]
    public async Task ImportDistinguishesConsumerPublisherAndRejectsTamperedContractScopeHashSealEpochAndOperation()
    {
        foreach (var tamper in new[] { "contract", "scope", "hash", "epoch", "unsealed", "operation", "kind" })
        {
            await using var f = await Fixture.Create(); var tenant = Guid.NewGuid(); var op = Guid.NewGuid(); var gen = Guid.NewGuid(); var consumer = Owner + ".Consumer";
            await f.Runtime.BeginAsync(op, tenant, gen, [Participant(Owner), Participant(consumer)]); await f.Runtime.PrepareStandbyAsync(op, Owner, 1); await f.Runtime.PrepareStandbyAsync(op, consumer, 1);
            f.Db.Add(new ProbeSource { Id = Guid.NewGuid(), TenantId = tenant, Value = "immutable" }); await f.Db.SaveChangesAsync();
            var coordinator = Coordinator(f, new ProbeExporter(f.Db)); var exportId = Guid.NewGuid(); await coordinator.FreezeAsync(new(op, exportId, tenant, Owner, gen, 1));
            using (await coordinator.EnterAuthoritativeImportAsync(op, consumer, 1, exportId, 0))
            { Assert.Equal(consumer, f.Runtime.Current!.Owner); Assert.Equal(Owner, f.Runtime.Current.Import!.SourceOwner); }
            var state = await f.Db.Set<FrozenExportState>().SingleAsync(); var fact = await f.Db.Set<FrozenExportFact>().SingleAsync();
            if (tamper == "contract") fact.ContractName = "Unregistered.EvilContract, ArbitraryAssembly";
            if (tamper == "scope") fact.CompanyId = Guid.NewGuid();
            if (tamper == "hash") fact.Payload = [1, 2, 3];
            if (tamper == "epoch") state.GenerationId = Guid.NewGuid();
            if (tamper == "unsealed") state.Sealed = false;
            if (tamper == "operation") state.OperationId = Guid.NewGuid();
            if (tamper == "kind") state.Kind = ProjectionImportKind.DerivedReconciliation;
            await f.Db.SaveChangesAsync(); await Assert.ThrowsAnyAsync<Exception>(() => coordinator.EnterAuthoritativeImportAsync(op, consumer, 1, exportId, 0)); Assert.Null(f.Runtime.Current);
        }
    }
    public sealed class FacetWriter(IModuleStore<TestOwner> store, IProjectionExecutionContext context) : IIntegrationEventHandler<ProbeEvent>
    {
        public int Applied { get; private set; }
        public async Task HandleAsync(ProbeEvent message, CancellationToken ct = default)
        {
            await store.WriteAsync(async token =>
            {
                var row = await store.Query<ProbeProjection>().SingleAsync(x => x.Id == message.SourceId, token);
                var reconciliation = context.Current is { IsStandby: true, Import: not null };
                if (row.SourceVersion > message.SourceVersion || row.SourceVersion == message.SourceVersion && !reconciliation) return true;
                row.SourceVersion = message.SourceVersion; row.Value = message.Value; Applied++; return true;
            }, ct);
        }
    }
    private sealed class ProbeDerivedExporter(IModuleStore<TestOwner> store, IProjectionExecutionContext context) : IFrozenDerivedReferenceExporter
    {
        public string Owner => ProjectionEpochRuntimeTests.Owner; public IReadOnlyCollection<Type> ContractTypes => [typeof(ProbeEvent)];
        public bool WriteRejected { get; private set; } public bool PublishRejected { get; private set; }
        public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct)
        {
            Assert.True(context.Current!.ReadOnly); Assert.True(context.Current.FixedGeneration); Assert.True(context.Current.AllCompanies);
            try { await store.WriteAsync(async token => { await Task.CompletedTask; return true; }, ct); } catch (InvalidOperationException) { WriteRejected = true; }
            try { await store.PublishAsync(new ProbeEvent { TenantId = request.TenantId }, ct); } catch (InvalidOperationException) { PublishRejected = true; }
            foreach (var row in await store.Query<ProbeProjection>().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(ct))
                await writer.WriteAsync(new ProbeEvent { SourceId = row.Id, SourceVersion = row.SourceVersion, TenantId = row.TenantId, CompanyId = row.CompanyId, Value = "derived:" + row.Value }, row.Id.ToString("D"), row.SourceVersion, ct);
        }
    }
    public sealed class TestOwner { }
    public sealed class ProjectionWriter(IModuleStore<TestOwner> store) : IIntegrationEventHandler<ProbeEvent>
    {
        public int Calls { get; private set; }
        public async Task HandleAsync(ProbeEvent message, CancellationToken ct = default)
        {
            await store.WriteAsync(async token =>
            {
                var row = await store.Query<ProbeProjection>().SingleOrDefaultAsync(x => x.Id == message.EventId, token);
                if (row is null) store.Add(new ProbeProjection { Id = message.EventId, TenantId = message.TenantId, CompanyId = message.CompanyId, Value = message.Value });
                else row.Value = message.Value;
                Calls++; return true;
            }, ct);
        }
    }
    public sealed class CommandWriter : IIntegrationEventHandler<ProbeEvent>
    {
        public int Calls { get; private set; }
        public Task HandleAsync(ProbeEvent message, CancellationToken ct = default) { Calls++; return Task.CompletedTask; }
    }
    private static IEventSerializer CreateSerializer()
    {
        var type = typeof(IEventSerializer).Assembly.GetTypes().Single(t => !t.IsAbstract && typeof(IEventSerializer).IsAssignableFrom(t));
        var constructor = type.GetConstructors().Single();
        var arguments = constructor.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : p.ParameterType == typeof(System.Text.Json.JsonSerializerOptions) ? new System.Text.Json.JsonSerializerOptions() : null).ToArray();
        return (IEventSerializer)constructor.Invoke(arguments);
    }
    private static ProjectionParticipant Participant(string owner) => new(owner, EmptyDigest, 1);
    private static FrozenExportCoordinator Coordinator(Fixture f, IFrozenReferenceExporter exporter) => new(f.Db, f.Runtime, CreateSerializer(), new FrozenContractRegistry([typeof(ProbeEvent)]), [exporter]);
    public sealed class ProbeProjection : ProjectionEntity { public string Value { get; set; } = ""; public long SourceVersion { get; set; } }
    public sealed class ProbeSource : SetupEntity { public string Value { get; set; } = ""; }
    public sealed record ProbeEvent : IIntegrationEvent
    {
        public Guid EventId { get; init; } = Guid.NewGuid(); public Guid TenantId { get; init; }
        public Guid SourceId { get; init; } public long SourceVersion { get; init; }
        public Guid CompanyId { get; init; } public string Value { get; init; } = "";
        public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    }
    private sealed class ProbeExporter(ProbeDb db) : IFrozenReferenceExporter
    {
        public string Owner => ProjectionEpochRuntimeTests.Owner;
        public IReadOnlyCollection<Type> ContractTypes => [typeof(ProbeEvent)];
        public async Task ExportAsync(FrozenExportRequest r, IFrozenReferenceWriter writer, CancellationToken ct)
        {
            foreach (var row in await db.Set<ProbeSource>().AsNoTracking().Where(x => x.TenantId == r.TenantId).OrderBy(x => x.Id).ToArrayAsync(ct))
                await writer.WriteAsync(new ProbeEvent { SourceId = row.Id, SourceVersion = row.Version, TenantId = row.TenantId, CompanyId = row.CompanyId, Value = row.Value }, row.Id.ToString("D"), row.Version, ct);
        }
    }
    private sealed class EmptyExporter(string owner) : IFrozenReferenceExporter
    {
        public string Owner => owner;
        public IReadOnlyCollection<Type> ContractTypes => [];
        public Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class ProbeVerifier(string owner, ProbeDb db) : IProjectionGenerationVerifier
    {
        public string Owner => owner;
        public async Task<ProjectionOwnerVerification> VerifyAsync(Guid tenant, Guid generation, CancellationToken ct) =>
            new(0, await db.Set<ProbeProjection>().CountAsync(x => x.TenantId == tenant && x.GenerationId == generation, ct), EmptyDigest);
    }
    public sealed class ProbeDb(DbContextOptions<TestRootDb> options) : TestRootDb(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            model.AddProjectionEpochRuntimeEntities(); model.AddFrozenExportEntities(); model.ApplyErpMessagingSchema();
            ProjectionModel.ConfigureProjection(model.Entity<ProbeProjection>(), "ProbeProjection");
            SetupModel.Configure(model.Entity<ProbeSource>(), "ProbeSource");
            model.Entity<SetupEventReceipt>().HasKey(x => new { x.Consumer, x.Effect, x.EventId });
        }
    }
    private sealed class Fixture : IAsyncDisposable
    {
        public required SqliteConnection Connection { get; init; }
        public required ProbeDb Db { get; init; }
        public required ProjectionEpochRuntime Runtime { get; set; }
        public static async Task<Fixture> Create()
        {
            var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
            var db = new ProbeDb(new DbContextOptionsBuilder<TestRootDb>().UseSqlite(connection).Options); await db.Database.EnsureCreatedAsync();
            return new() { Connection = connection, Db = db, Runtime = new ProjectionEpochRuntime(db) };
        }
        public async ValueTask DisposeAsync() { await Db.DisposeAsync(); await Connection.DisposeAsync(); }
    }
}
