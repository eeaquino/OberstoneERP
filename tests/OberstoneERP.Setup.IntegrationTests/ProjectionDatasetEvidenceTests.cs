extern alias erp;
using RootDb = erp::OberstoneERP.OberstoneDbContext;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Anoi.ModuleMessenger.Storage;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using Xunit;

namespace OberstoneERP.Tests;
/// <summary>Real source exporters and independent Inventory.Common expected/actual readers on test-owned SQLite only; not full rebuild/cutover certification.</summary>
public sealed class ProjectionDatasetEvidenceTests
{
    private const string Owner = "Inventory.Common";
    [Fact]
    public async Task ActualSealedMastersProduceIndependentExpectedRowsAndGenuineProgressBeforePreparation()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(); var dataset = prepared.Dataset;
        CanonicalProjectionEvidence before;
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
            before = await Expected(sp).BuildAsync(dataset); Assert.Equal(2, before.RowCount);
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.ReadAsync(dataset.Binding)); // No source import/progress exists yet.
        }
        await f.Import(prepared);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>(); var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
            var expected = await Expected(sp).BuildAsync(dataset); Assert.Equal(before, expected);
            var progress = await coordinator.ReadAsync(dataset.Binding); Assert.Equal(dataset.Binding.Head, progress.AppliedThrough); Assert.True(RebuildProofs.IsDigest(progress.ProofDigest));
            using (await runtime.EnterDerivedExportAsync(prepared.Operation, Owner, 1))
            {
                var actual = await Actual(sp).ReadAsync(dataset.Binding);
                Assert.Equal(expected, actual);
                var verifier = new SealedProjectionGenerationVerifier(Owner, coordinator, runtime, sp);
                var verified = await verifier.VerifyAsync(prepared.Tenant, prepared.Generation, CancellationToken.None); Assert.Equal(2, verified.RowCount); Assert.Equal(expected.Digest, verified.Digest);
            }
            var gate = await runtime.FenceAsync(prepared.Operation, Owner, 1);
            await sp.GetRequiredService<FrozenExportCoordinator>().DrainAsync(prepared.Operation, Owner, 1, gate, prepared.Tenant);
            await runtime.MarkPreparedAsync(prepared.Operation, Owner, 1, gate, dataset.Binding.Head, expected.Digest);
            Assert.True((await db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.Owner == Owner && x.TenantId == prepared.Tenant)).Prepared);
            Assert.Equal(ProjectionGenerations.Legacy, await runtime.CurrentGenerationAsync(prepared.Tenant));
            Assert.Equal("LIVE-CORRUPT", (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == ProjectionGenerations.Legacy)).Code);
            Assert.Equal(999, (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == ProjectionGenerations.Legacy)).Version);
            Assert.Equal(3, (await db.Set<Company>().SingleAsync()).Version); Assert.Equal(4, (await db.Set<Item>().SingleAsync()).Version);
            Assert.Empty(await db.Set<Anoi.ModuleMessenger.EntityFrameworkCore.Entities.OutboxMessage>().ToArrayAsync());
            Assert.Empty(await db.Set<Anoi.ModuleMessenger.EntityFrameworkCore.Entities.ConsumerOffset>().ToArrayAsync()); Assert.Empty(await db.Set<SetupEventReceipt>().ToArrayAsync());
        }
    }
    [Fact]
    public async Task ShadowCorruptionNeverBecomesExpectedAndCurrentClaimRetryKeepsImmutableDataset()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(); await f.Import(prepared);
        CanonicalProjectionEvidence original;
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; original = await Expected(sp).BuildAsync(prepared.Dataset); var db = sp.GetRequiredService<RootDb>();
            var row = await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == prepared.Generation); row.Code = "SHADOW-CORRUPT"; await db.SaveChangesAsync();
            var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            using (await runtime.EnterDerivedExportAsync(prepared.Operation, Owner, 1))
                await Assert.ThrowsAsync<InvalidOperationException>(() => new SealedProjectionGenerationVerifier(Owner, sp.GetRequiredService<ProjectionDatasetCoordinator>(), runtime, sp).VerifyAsync(prepared.Tenant, prepared.Generation, CancellationToken.None));
            Assert.Equal(original, await Expected(sp).BuildAsync(prepared.Dataset));
            await runtime.PrepareStandbyAsync(prepared.Operation, Owner, 2);
        }
        await using (var retry = f.Services.CreateAsyncScope())
        {
            var sp = retry.ServiceProvider; var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => Expected(sp).BuildAsync(prepared.Dataset));
            var current = await coordinator.SealAsync(prepared.Request with { ClaimNumber = 2 });
            Assert.Equal(prepared.Dataset.Binding.DatasetId, current.Binding.DatasetId); Assert.Equal(prepared.Dataset.Binding.SourceManifestDigest, current.Binding.SourceManifestDigest);
            Assert.Equal(2, current.Binding.ClaimNumber); var evidence = await Expected(sp).BuildAsync(current); Assert.Equal(original.Digest, evidence.Digest);
            Assert.Equal(current.Binding.Head, (await coordinator.ReadAsync(current.Binding)).AppliedThrough);
        }
    }
    [Fact]
    public async Task RootBindingAliasContractHeaderAndSnapshotTamperingRejectBeforeExpectedBuilder()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal();
        await using var scope = f.Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var dataset = prepared.Dataset;
        foreach (var altered in new[]
        {
            dataset with { Binding = dataset.Binding with { Head = 1 } },
            dataset with { Binding = dataset.Binding with { ConsumerManifestDigest = RebuildProofs.Digest([1]) } },
            dataset with { Binding = dataset.Binding with { SourceManifestDigest = RebuildProofs.Digest([2]) } },
            dataset with { Binding = dataset.Binding with { GenerationId = Guid.NewGuid() } },
            dataset with { Binding = dataset.Binding with { ConsumerOwner = "Purchasing.Common" } },
            dataset with { Sources = dataset.Sources.Select(x => x with { SourceAlias = "FOREIGN" + x.SourceAlias }).ToArray() },
            dataset with { Sources = dataset.Sources.Select(x => x with { ContractName = "Foreign.CommandOrSaga" }).ToArray() }
        }) await Assert.ThrowsAnyAsync<Exception>(() => Expected(sp).BuildAsync(altered));
        var state = await db.Set<ProjectionDatasetSeal>().SingleAsync(); var originalHead = state.Head; state.Head++; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Expected(sp).BuildAsync(dataset)); state.Head = originalHead; await db.SaveChangesAsync();
        var source = await db.Set<FrozenExportState>().SingleAsync(x => x.Id == prepared.FinanceExport); var kind = source.Kind; source.Kind = ProjectionImportKind.DerivedReconciliation; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Expected(sp).BuildAsync(dataset)); source.Kind = kind; await db.SaveChangesAsync();
        Assert.Equal(2, (await Expected(sp).BuildAsync(dataset)).RowCount);
    }
    [Fact]
    public async Task MissingPartImportOrExactDeltaRangeCannotFabricateAppliedThrough()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal();
        await f.Replay.DispatchFrozenBatchAsync(new(prepared.Operation, Owner, prepared.Tenant, prepared.Generation, 1, prepared.FinanceExport, ProjectionImportKind.AuthoritativeFrozen));
        await f.Replay.ReplayLogBatchAsync(new(prepared.Operation, Owner, prepared.Tenant, prepared.Generation, 1, prepared.Dataset.Binding.Head, prepared.Dataset.FrozenHead));
        await using (var scope = f.Services.CreateAsyncScope()) await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<ProjectionDatasetCoordinator>().ReadAsync(prepared.Dataset.Binding));
        await f.Replay.DispatchFrozenBatchAsync(new(prepared.Operation, Owner, prepared.Tenant, prepared.Generation, 1, prepared.ItemsExport, ProjectionImportKind.AuthoritativeFrozen));
        await using var check = f.Services.CreateAsyncScope(); var sp = check.ServiceProvider;
        Assert.Equal(0, (await sp.GetRequiredService<ProjectionDatasetCoordinator>().ReadAsync(prepared.Dataset.Binding)).AppliedThrough);
        var db = sp.GetRequiredService<RootDb>(); var log = await db.Set<ProjectionReplayProgress>().SingleAsync(x => x.Phase == ProjectionReplayPhase.Log); log.HandlerManifestDigest = RebuildProofs.Digest([77]); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => sp.GetRequiredService<ProjectionDatasetCoordinator>().ReadAsync(prepared.Dataset.Binding));
    }
    [Fact]
    public async Task StoredAuditPrecisionMatchesEvidenceWithoutChangingExactSealedPayloadTicks()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(); await f.Import(prepared);
        await using var scope = f.Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
        ScopeReferenceChangedV1? actualSource = null;
        await foreach (var fact in coordinator.ReadAsync<ScopeReferenceChangedV1>(prepared.Dataset)) { actualSource = fact.Fact; Assert.Equal(823, fact.Fact.Timestamp.Ticks % 1000); Assert.Equal(RebuildProofs.Digest(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(fact.Fact, fact.Fact.GetType())), fact.PayloadDigest); }
        Assert.NotNull(actualSource); var source = actualSource!;
        var stored = await sp.GetRequiredService<RootDb>().Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == prepared.Generation);
        Assert.Equal(0, stored.ModifiedAt.Ticks % 1000); Assert.Equal(ProjectionCanonicalEvidence.StorageAuditPrecision(source.Timestamp), stored.ModifiedAt);
        var key = new CanonicalProjectionKey(Owner, "Scope:Company", prepared.Tenant, stored.CompanyId, stored.Id);
        var row = new CanonicalProjectionRow(key, 3, source.Timestamp, "{}");
        var raw = ProjectionCanonicalEvidence.Summarize(prepared.Dataset.Binding, [row]);
        Assert.Equal(raw.Digest, ProjectionCanonicalEvidence.Summarize(prepared.Dataset.Binding, [row with { SourceTimestamp = stored.ModifiedAt.ToOffset(TimeSpan.FromHours(2)) }]).Digest);
        Assert.NotEqual(raw.Digest, ProjectionCanonicalEvidence.Summarize(prepared.Dataset.Binding, [row with { SourceTimestamp = source.Timestamp.AddTicks(1000) }]).Digest);
    }
    [Fact]
    public async Task ExactPinnedDeltaHeadUsesRealLogProgressAndOriginalSourceIdentityRemainsUnsealed()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(); ProjectionFactDataset later;
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(new EventEnvelope { EventId = Guid.NewGuid(), EventName = "Unrelated.GlobalAdvance", EventVersion = 1, TypeName = "Unknown.NoAssemblyMustBeLoaded", Payload = [1], Timestamp = DateTimeOffset.UtcNow });
            later = await sp.GetRequiredService<ProjectionDatasetCoordinator>().SealAsync(prepared.Request with { Head = 1 });
            Assert.Equal(0, later.FrozenHead); Assert.Equal(1, later.Binding.Head); Assert.NotEqual(prepared.Dataset.Binding.DatasetId, later.Binding.DatasetId);
            Assert.Equal((await Expected(sp).BuildAsync(prepared.Dataset)).Digest, (await Expected(sp).BuildAsync(later)).Digest);
        }
        await f.Import(prepared with { Dataset = later });
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
            Assert.Equal(1, (await coordinator.ReadAsync(later.Binding)).AppliedThrough);
            // A completed larger log range is not substituted for the requested exact old range.
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.ReadAsync(prepared.Dataset.Binding));
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SealAsync(prepared.Request with { Head = 2 }));
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SealAsync(prepared.Request with { Sources = prepared.Request.Sources.Select(x => x with { SourceAlias = "Forged" + x.SourceAlias }).ToArray() }));
            // Post-freeze originals keep their actual envelope ID and remain unsealed, even for equal-clock semantic duplicates.
            ScopeReferenceChangedV1? snapshot = null; await foreach (var fact in coordinator.ReadAsync<ScopeReferenceChangedV1>(later)) snapshot = fact.Fact;
            var changed = snapshot! with { EventId = Guid.NewGuid() };
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(sp.GetRequiredService<IEventSerializer>().CreateEnvelope(changed, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
            var conflicting = await coordinator.SealAsync(prepared.Request with { Head = 2 }); var deltaSeen = false;
            await foreach (var fact in coordinator.ReadAsync<ScopeReferenceChangedV1>(conflicting))
                if (fact.Origin == ProjectionFactOrigin.PostFreezeDelta) { deltaSeen = true; Assert.Equal(Guid.Empty, fact.SealId); Assert.Equal(2, fact.Position); Assert.Equal(changed.EventId, fact.Fact.EventId); }
            Assert.True(deltaSeen);
            // A different original envelope ID with equal semantic body/audit is harmless; exact payload identity is preserved, not rewritten.
            Assert.Equal((await Expected(sp).BuildAsync(later)).Digest, (await Expected(sp).BuildAsync(conflicting)).Digest);
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(sp.GetRequiredService<IEventSerializer>().CreateEnvelope(changed with { EventId = Guid.NewGuid(), Code = "CONFLICTING-SEMANTICS" }, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
            var semanticConflict = await coordinator.SealAsync(prepared.Request with { Head = 3 });
            await Assert.ThrowsAsync<InvalidOperationException>(() => Expected(sp).BuildAsync(semanticConflict));
        }
    }
    [Fact]
    public async Task InfrastructureOnlyPublishedMetadataScopesRequireActualPointerAllHeldGatesAndRecoveredClaim()
    {
        // Scope-admission infrastructure proof ONLY. Publisher Prepared metadata below is test-owned;
        // this is NOT certification of their owner canonical implementations or final catch-up/release.
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(); await f.Import(prepared);
        await using var scope = f.Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
        var expected = await Expected(sp).BuildAsync(prepared.Dataset); var token = await runtime.FenceAsync(prepared.Operation, Owner, 1);
        await sp.GetRequiredService<FrozenExportCoordinator>().DrainAsync(prepared.Operation, Owner, 1, token, prepared.Tenant);
        await runtime.MarkPreparedAsync(prepared.Operation, Owner, 1, token, prepared.Dataset.Binding.Head, expected.Digest);
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 1, token));
        var publishers = await db.Set<ProjectionModuleEpoch>().Where(x => x.TenantId == prepared.Tenant && x.Owner != Owner).ToArrayAsync();
        foreach (var publisher in publishers) { publisher.Prepared = true; publisher.PreparedThrough = 0; publisher.PreparedDigest = (await db.Set<FrozenExportState>().SingleAsync(x => x.Owner == publisher.Owner && x.OperationId == prepared.Operation)).BindingDigest; }
        await db.SaveChangesAsync(); await runtime.PublishTenantEpochAsync(prepared.Operation, 0);
        using (await runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 1, token))
        { Assert.True(runtime.Current!.ReadOnly); Assert.True(runtime.Current.AllCompanies); Assert.Equal(prepared.Generation, runtime.Current.GenerationId); Assert.Null(runtime.Current.Import); }
        await runtime.RecoverPublishedClaimAsync(prepared.Operation, Owner, 1, 2, token);
        var gate = await db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.TenantId == prepared.Tenant && x.Owner == Owner); Assert.True(gate.Prepared); Assert.True(gate.Fenced); Assert.Equal(token, gate.GateToken); Assert.Equal(prepared.Generation, await runtime.CurrentGenerationAsync(prepared.Tenant));
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 1, token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 2, Guid.NewGuid()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterPostPublicationCatchUpAsync(prepared.Operation, Owner, Guid.Empty, 2, token)); // No actual batch transaction.
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            using (await runtime.EnterPostPublicationCatchUpAsync(prepared.Operation, Owner, Guid.Empty, 2, token))
            { Assert.True(runtime.Current!.IsStandby); Assert.True(runtime.Current.AllCompanies); Assert.False(runtime.Current.ReadOnly); Assert.Null(runtime.Current.Import); Assert.Equal(prepared.Generation, runtime.Current.GenerationId); }
            await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.GuardWriteAsync("Finance.Common", prepared.Tenant)); // Ordinary source writes remain fenced.
            await tx.RollbackAsync();
        }
        var current = prepared.Dataset with { Binding = prepared.Dataset.Binding with { ClaimNumber = 2 } };
        Assert.Equal(expected.Digest, (await Expected(sp).BuildAsync(current)).Digest); Assert.Equal(0, (await sp.GetRequiredService<ProjectionDatasetCoordinator>().ReadAsync(current.Binding)).AppliedThrough);
        // Publication is never permission to import new authoritative/derived facts or silently release gates.
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Replay.DispatchFrozenBatchAsync(new(prepared.Operation, Owner, prepared.Tenant, prepared.Generation, 2, prepared.FinanceExport, ProjectionImportKind.AuthoritativeFrozen)));
        var pointer = await db.Set<RootTenantProjectionVisibility>().SingleAsync(x => x.TenantId == prepared.Tenant); pointer.GenerationId = Guid.NewGuid(); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 2, token)); pointer.GenerationId = prepared.Generation; await db.SaveChangesAsync();
        publishers[0].Fenced = false; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 2, token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Expected(sp).BuildAsync(current));
    }
    [Fact]
    public async Task UniversalActualTwelveInitialDrainIsImmutableWhenFinanceCoverageAndConsumerClaimAdvance()
    {
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(universal: true);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            var seal = await db.Set<ProjectionDatasetSeal>().SingleAsync(); var initial = await db.Set<ProjectionFenceDrainEvidence>().SingleAsync(x => x.Phase == ProjectionDrainPhase.Initial);
            Assert.Equal(initial.BindingDigest, seal.InitialDrainBindingDigest); Assert.Equal(0, initial.LogHead);
            Assert.Equal(12, await db.Set<ProjectionModuleEpoch>().CountAsync(x => x.OperationId == prepared.Operation && x.Fenced));
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(new EventEnvelope { EventId = Guid.NewGuid(), EventName = "Unrelated.LaterCoverage", EventVersion = 1, TypeName = "Unknown.OutsideClosedSourceManifest", Payload = [1], Timestamp = DateTimeOffset.UtcNow });
            var finance = await db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.Owner == "Finance.Common" && x.TenantId == prepared.Tenant);
            await sp.GetRequiredService<FrozenExportCoordinator>().DrainAsync(prepared.Operation, "Finance.Common", 1, finance.GateToken, prepared.Tenant);
            Assert.Equal(1, finance.DrainedThrough); Assert.Equal(0, (await db.Set<FrozenExportState>().SingleAsync(x => x.Id == prepared.FinanceExport)).SourceHead);
            await runtime.PrepareStandbyAsync(prepared.Operation, Owner, 2);
            var retry = await coordinator.SealAsync(prepared.Request with { ClaimNumber = 2 });
            Assert.Equal(prepared.Dataset.Binding.DatasetId, retry.Binding.DatasetId); Assert.Equal(prepared.Dataset.Binding.SourceManifestDigest, retry.Binding.SourceManifestDigest);
            Assert.Equal(0, retry.FrozenHead); Assert.Equal(2, (await Expected(sp).BuildAsync(retry)).RowCount);
            Assert.Equal(1, finance.GreatestClaim); // Source loan does not rewrite the publisher's independent claim.
            var later = await coordinator.SealAsync(prepared.Request with { ClaimNumber = 2, Head = 1 }); Assert.Equal(0, later.FrozenHead); Assert.Equal(1, later.Binding.Head);
            var digest = initial.BindingDigest; initial.BindingDigest = RebuildProofs.Digest([9]); await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => Expected(sp).BuildAsync(later)); initial.BindingDigest = digest; await db.SaveChangesAsync();
            Assert.Equal(2, (await Expected(sp).BuildAsync(later)).RowCount);
        }
    }
    [Fact]
    public async Task InfrastructureOnlyV2FinalDatasetUsesGenuineFixedDrainAndLeaseWhileOldEntriesAndExpiredWorkerCannotWrite()
    {
        // OTHER owners' Prepared metadata is TEST-OWNED admission state, not owner canonical/full-cutover certification.
        await using var f = await Fixture.Create(); var prepared = await f.SeedAndSeal(universal: true); await f.Import(prepared);
        ProjectionRebuildWorkerLease lease; ProjectionFactDataset finalDataset;
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>(); var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
            var expected = await Expected(sp).BuildAsync(prepared.Dataset); var token = await runtime.FenceAsync(prepared.Operation, Owner, 1);
            await sp.GetRequiredService<FrozenExportCoordinator>().DrainAsync(prepared.Operation, Owner, 1, token, prepared.Tenant); await runtime.MarkPreparedAsync(prepared.Operation, Owner, 1, token, 0, expected.Digest);
            var initial = await db.Set<ProjectionFenceDrainEvidence>().SingleAsync(x => x.Phase == ProjectionDrainPhase.Initial);
            foreach (var gate in await db.Set<ProjectionModuleEpoch>().Where(x => x.TenantId == prepared.Tenant && x.Owner != Owner).ToArrayAsync()) { gate.Prepared = true; gate.PreparedThrough = 0; gate.PreparedDigest = initial.SourceManifestDigest; }
            await db.SaveChangesAsync(); await runtime.PublishTenantEpochAsync(prepared.Operation, 0); // Non-V2 TEST-OWNED publication admission only.
            var worker = Guid.NewGuid(); var operation = new ProjectionRebuildOperation { Id = prepared.Operation, TenantId = prepared.Tenant, Generation = prepared.Generation, Mode = RebuildMode.TenantGlobalCatalog, State = "Running", ClaimNumber = 1, LeaseOwner = worker, LeaseUntilUtcTicks = DateTime.UtcNow.AddMinutes(10).Ticks };
            db.Add(operation); db.Add(ProjectionRebuildBridgeState.Enroll(operation, ProjectionGenerations.Legacy, ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray(), initial.SourceManifestDigest, prepared.Dataset.Binding.ConsumerManifestDigest, RebuildProofs.Digest([7]))); await db.SaveChangesAsync();
            await using (var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
            {
                // Invoke the actual INTERNAL ROOT mint entry; never forge/construct a capability.
                lease = await (Task<ProjectionRebuildWorkerLease>)typeof(ProjectionRebuildWorkerLeaseGuard).GetMethod("MintAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(new ProjectionRebuildWorkerLeaseGuard(), [db, operation.Id, worker, 1L, CancellationToken.None])!;
                await tx.CommitAsync();
            }
            await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.PrepareStandbyAsync(prepared.Operation, Owner, 1));
            await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.FenceAsync(prepared.Operation, Owner, 1));
            await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.PublishTenantEpochAsync(prepared.Operation, 0));
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SealAsync(prepared.Request));
            await Assert.ThrowsAsync<InvalidOperationException>(() => f.Replay.ReplayLogBatchAsync(new(prepared.Operation, Owner, prepared.Tenant, prepared.Generation, 1, 0)));
            await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.GuardedPublishTenantEpochAsync(prepared.Operation, 0, lease)); // Genuine V2 source-only publication proof is still unsupported by this admission fixture.
            await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.ReleaseAsync(prepared.Operation, Owner, 1, token));
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SealFinalAsync(new(prepared.Dataset.Binding.DatasetId, Owner, lease))); // No immutable final drain yet.
            ScopeReferenceChangedV1? scopeFact = null; await foreach (var fact in coordinator.ReadAsync<ScopeReferenceChangedV1>(prepared.Dataset)) scopeFact = fact.Fact;
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(sp.GetRequiredService<IEventSerializer>().CreateEnvelope(scopeFact! with { EventId = Guid.NewGuid(), Version = 4, Code = "FINAL-ACTUAL" }, "Erp.Finance.Common.ScopeReferenceChanged.V1", 1));
            PartChangedV1? partFact = null; await foreach (var fact in coordinator.ReadAsync<PartChangedV1>(prepared.Dataset)) partFact = fact.Fact;
            var poisoned = sp.GetRequiredService<IEventSerializer>().CreateEnvelope(partFact! with { EventId = Guid.NewGuid() }, "Erp.Inventory.Items.PartChanged.V1", 1); poisoned = poisoned with { Payload = [1] };
            await sp.GetRequiredService<IEventStoreStorage>().AppendEventAsync(poisoned);
        }
        var finalDrain = await f.Services.GetRequiredService<ProjectionFenceDrainCoordinator>().CaptureFinalHeadAsync(prepared.Operation, 1, lease: lease); Assert.Equal(ProjectionFenceDrainState.Drained, finalDrain.State); Assert.Equal(2, finalDrain.Evidence!.LogHead);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>();
            finalDataset = await coordinator.SealFinalAsync(new(prepared.Dataset.Binding.DatasetId, Owner, lease));
            var retry = await coordinator.SealFinalAsync(new(prepared.Dataset.Binding.DatasetId, Owner, lease)); Assert.Equal(finalDataset.Binding.DatasetId, retry.Binding.DatasetId);
            Assert.Equal(2, finalDataset.Binding.Head); Assert.Equal(prepared.Dataset.FrozenHead, finalDataset.FrozenHead); Assert.Equal(prepared.Dataset.Binding.SourceManifestDigest, finalDataset.Binding.SourceManifestDigest);
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.ReadAsync(finalDataset.Binding)); // No final range progress fabricated by sealing.
        }
        await Assert.ThrowsAnyAsync<Exception>(() => f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease, 100)));
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>();
            Assert.Equal(3, (await db.Set<InventoryScopeReference>().SingleAsync(x => x.GenerationId == prepared.Generation)).Version); // Earlier pure effect was rolled back with poison.
            Assert.False(await db.Set<ProjectionReplayProgress>().AnyAsync(x => x.Phase == ProjectionReplayPhase.Log && x.DatasetHead == 2));
            PartChangedV1? part = null; await foreach (var fact in sp.GetRequiredService<ProjectionDatasetCoordinator>().ReadAsync<PartChangedV1>(prepared.Dataset)) part = fact.Fact;
            var log = await db.Set<EventLog>().SingleAsync(x => x.SequenceNumber == 2); var repaired = sp.GetRequiredService<IEventSerializer>().CreateEnvelope(part! with { EventId = log.EventId }, "Erp.Inventory.Items.PartChanged.V1", 1); log.Payload = repaired.Payload; await db.SaveChangesAsync();
        }
        var replay = await f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease, 1)); Assert.Equal(1, replay.Cursor); Assert.Equal(1, replay.AppliedEffects); Assert.True(replay.HasMore);
        replay = await f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease, 1)); Assert.Equal(2, replay.Cursor); Assert.False(replay.HasMore);
        var duplicate = await f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease, 1)); Assert.Equal(replay.AppliedEffects, duplicate.AppliedEffects);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var coordinator = sp.GetRequiredService<ProjectionDatasetCoordinator>(); Assert.Equal(2, (await coordinator.ReadAsync(finalDataset.Binding)).AppliedThrough);
            var runtime = sp.GetRequiredService<ProjectionEpochRuntime>(); var gate = await db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.TenantId == prepared.Tenant && x.Owner == Owner);
            using (await runtime.EnterPostPublicationVerificationAsync(prepared.Operation, Owner, 1, gate.GateToken)) Assert.Equal(2, (await sp.GetServices<IProjectionGenerationVerifier>().Single(x => x.Owner == Owner).VerifyAsync(prepared.Tenant, prepared.Generation, CancellationToken.None)).RowCount);
            var seal = await db.Set<ProjectionDatasetSeal>().SingleAsync(x => x.Id == finalDataset.Binding.DatasetId); var digest = seal.FinalDrainBindingDigest; seal.FinalDrainBindingDigest = RebuildProofs.Digest([8]); await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease))); seal.FinalDrainBindingDigest = digest; await db.SaveChangesAsync();
            Assert.Equal(2, (await coordinator.ReadAsync(finalDataset.Binding)).AppliedThrough);
            var operation = await db.Set<ProjectionRebuildOperation>().SingleAsync();
            await db.Set<ProjectionRebuildBridgeState>().ExecuteUpdateAsync(s => s.SetProperty(x => x.PlanDigest, RebuildProofs.Digest(new byte[] { 44 })));
            await Assert.ThrowsAsync<InvalidOperationException>(() => f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease)));
            await db.Set<ProjectionRebuildBridgeState>().ExecuteUpdateAsync(s => s.SetProperty(x => x.PlanDigest, lease.PlanDigest));
            operation.LeaseOwner = Guid.NewGuid(); operation.ClaimNumber = 2; operation.Version++; await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, lease)));
            ProjectionRebuildWorkerLease next;
            await using (var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
            { next = await (Task<ProjectionRebuildWorkerLease>)typeof(ProjectionRebuildWorkerLeaseGuard).GetMethod("MintAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(new ProjectionRebuildWorkerLeaseGuard(), [db, operation.Id, operation.LeaseOwner!.Value, 2L, CancellationToken.None])!; await tx.CommitAsync(); }
            await runtime.GuardedRecoverPublishedClaimAsync(prepared.Operation, Owner, 1, 2, gate.GateToken, next);
            var recovered = await coordinator.SealFinalAsync(new(prepared.Dataset.Binding.DatasetId, Owner, next)); Assert.Equal(finalDataset.Binding.DatasetId, recovered.Binding.DatasetId); Assert.Equal(finalDataset.Binding.SourceManifestDigest, recovered.Binding.SourceManifestDigest);
            await f.Replay.ReplayFinalLogBatchAsync(new(recovered.Binding.DatasetId, Owner, next)); Assert.Equal(2, (await coordinator.ReadAsync(recovered.Binding)).AppliedThrough);
            operation.LeaseUntilUtcTicks = DateTime.UtcNow.Ticks - 1; await db.SaveChangesAsync();
            var expired = await Assert.ThrowsAsync<InvalidOperationException>(() => f.Replay.ReplayFinalLogBatchAsync(new(finalDataset.Binding.DatasetId, Owner, next))); Assert.Equal("RebuildWorkerLeaseExpired", expired.Message);
            await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SealFinalAsync(new(prepared.Dataset.Binding.DatasetId, Owner, next)));
            Assert.Equal(12, await db.Set<ProjectionModuleEpoch>().CountAsync(x => x.OperationId == prepared.Operation && x.Fenced));
        }
    }
    private static IOwnerExpectedProjectionBuilder Expected(IServiceProvider sp) => sp.GetServices<IOwnerExpectedProjectionBuilder>().Single(x => x.Owner == Owner);
    private static IOwnerActualProjectionReader Actual(IServiceProvider sp) => sp.GetServices<IOwnerActualProjectionReader>().Single(x => x.Owner == Owner);
    public sealed class DatasetDb(DbContextOptions<RootDb> options) : RootDb(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            base.OnModelCreating(model);
            // Isolated linked-source checks can have a baseline CLR type with the same table/name.
            // In the actual integration build all types already match and this correction is a no-op.
            foreach (var type in new[] { typeof(ProjectionReplayProgress), typeof(RootTenantProjectionVisibility), typeof(ProjectionEpochOperation), typeof(ProjectionModuleEpoch), typeof(ProjectionGenerationReceipt), typeof(FrozenExportState), typeof(FrozenExportChunk), typeof(FrozenExportFact), typeof(SetupEventReceipt), typeof(ProjectionDatasetSeal), typeof(ProjectionDatasetSelection), typeof(ProjectionFenceDrainEvidence), typeof(SourceOnlyPublicationEvidence) })
                foreach (var old in model.Model.GetEntityTypes().Where(x => x.ClrType.FullName == type.FullName && x.ClrType != type).Select(x => x.ClrType).ToArray()) model.Ignore(old);
            ProjectionEpochModel.AddProjectionEpochRuntimeEntities(model); FrozenExportModel.AddFrozenExportEntities(model);
            ProjectionReplayModel.AddProjectionReplayEntities(model); ProjectionDatasetModel.AddProjectionDatasetEntities(model); ProjectionFenceDrainModel.AddProjectionFenceDrainEntities(model); SourceOnlyPublicationModel.AddSourceOnlyPublicationEntities(model);
            model.Entity<SetupEventReceipt>(b => { b.ToTable("__Setup_EventReceipts"); b.HasKey(x => new { x.Consumer, x.Effect, x.EventId }); b.Property(x => x.Consumer).HasMaxLength(100); b.Property(x => x.Effect).HasMaxLength(64); b.Property(x => x.PayloadHash).HasMaxLength(64); });
        }
    }
    private sealed record Prepared(Guid Operation, Guid Tenant, Guid Generation, Guid FinanceExport, Guid ItemsExport, ProjectionFactDataset Dataset, SealProjectionDatasetRequest Request);
    private sealed class Fixture : IAsyncDisposable
    {
        public required SqliteConnection Keeper { get; init; } public required ServiceProvider Services { get; init; }
        public ProjectionReplayCoordinator Replay => new(Services.GetRequiredService<IServiceScopeFactory>());
        public static async Task<Fixture> Create()
        {
            var cs = "Data Source=ProjectionDatasetTests_" + Guid.NewGuid().ToString("N") + ";Mode=Memory;Cache=Shared"; var keeper = new SqliteConnection(cs); await keeper.OpenAsync();
            var services = new ServiceCollection(); services.AddLogging(); services.AddHttpContextAccessor();
            services.AddScoped<RootDb>(_ => new DatasetDb(new DbContextOptionsBuilder<RootDb>().UseSqlite(cs).Options)); services.AddScoped(typeof(IModuleStore<>), typeof(ModuleStore<>));
            SetupComposition.AddSetupModules(services);
            services.AddScoped<ProjectionEpochRuntime>(sp => new(sp.GetRequiredService<RootDb>(), verifierFactory: () => sp.GetServices<IProjectionGenerationVerifier>(), services: sp));
            services.AddScoped<IProjectionEpochRuntime>(sp => sp.GetRequiredService<ProjectionEpochRuntime>()); services.AddScoped<IProjectionExecutionContext>(sp => sp.GetRequiredService<ProjectionEpochRuntime>());
            services.AddScoped<IProjectionHandlerRegistry>(sp => new ProjectionHandlerRegistry(sp.GetServices<ProjectionHandlerRegistration>().Distinct()));
            services.AddScoped<FrozenContractRegistry>(sp => new FrozenContractRegistry(sp.GetServices<IFrozenReferenceExporter>().Concat(sp.GetServices<IFrozenDerivedReferenceExporter>()).SelectMany(x => x.ContractTypes).Distinct()));
            services.AddScoped<FrozenExportCoordinator>(sp => new(sp.GetRequiredService<RootDb>(), sp.GetRequiredService<ProjectionEpochRuntime>(), sp.GetRequiredService<IEventSerializer>(), sp.GetRequiredService<FrozenContractRegistry>(), sp.GetServices<IFrozenReferenceExporter>(), sp.GetServices<IFrozenDerivedReferenceExporter>())); services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<RootDb>()); services.AddEf10MessagingStorage<RootDb>();
            // Fresh actual owner source supplies the additive SourceContracts SPI in the isolated baseline run.
            services.RemoveAll<IOwnerExpectedProjectionBuilder>(); services.RemoveAll<IOwnerActualProjectionReader>();
            services.AddScoped<IOwnerExpectedProjectionBuilder, InventoryCommonExpectedProjectionBuilder>(); services.AddScoped<IOwnerActualProjectionReader, InventoryCommonActualProjectionReader>();
            services.AddSingleton<IProjectionRebuildLeaseGuard, ProjectionRebuildWorkerLeaseGuard>();
            services.AddSingleton<ProjectionFenceDrainCoordinator>();
            services.AddScoped<ProjectionDatasetCoordinator>(); services.AddScoped<IFrozenProjectionFactReader>(sp => sp.GetRequiredService<ProjectionDatasetCoordinator>());
            services.AddScoped<IProjectionProgressEvidenceReader>(sp => sp.GetRequiredService<ProjectionDatasetCoordinator>());
            services.AddScoped<IProjectionGenerationVerifier>(sp => new SealedProjectionGenerationVerifier(Owner, sp.GetRequiredService<ProjectionDatasetCoordinator>(), sp.GetRequiredService<ProjectionEpochRuntime>(), sp));
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true }); await using var scope = provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<RootDb>().Database.EnsureCreatedAsync(); return new() { Keeper = keeper, Services = provider };
        }
        public async Task<Prepared> SeedAndSeal(bool universal = false)
        {
            var op = Guid.NewGuid(); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var generation = Guid.NewGuid(); var currency = Guid.NewGuid(); var uom = Guid.NewGuid(); var group = Guid.NewGuid(); var part = Guid.NewGuid(); var finance = Guid.NewGuid(); var items = Guid.NewGuid();
            await using var scope = Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var db = sp.GetRequiredService<RootDb>(); var stamp = new DateTime(DateTime.UtcNow.Ticks / 1000 * 1000 + 823, DateTimeKind.Utc);
            db.Add(new Tenant { Id = tenant, Code = "TENANT", Name = "Tenant", CreatedAt = stamp }); db.Add(new Currency { Id = currency, TenantId = tenant, Code = "USD", Name = "Dollar", Symbol = "$", CreatedAt = stamp });
            db.Add(new Company { Id = company, TenantId = tenant, DefaultCurrencyId = currency, Code = "MASTER", Name = "Company", Version = 3, CreatedAt = stamp });
            db.Add(new UnitOfMeasure { Id = uom, TenantId = tenant, Code = "EA", Name = "Each", CreatedAt = stamp });
            db.Add(new ItemGroup { Id = group, TenantId = tenant, CompanyId = company, Code = "GROUP", Name = "Group", CreatedAt = stamp });
            db.Add(new Item { Id = part, TenantId = tenant, CompanyId = company, ItemGroupId = group, BaseUomId = uom, ItemNumber = "PART-MASTER", Name = "Part", Version = 4, CreatedAt = stamp });
            db.Add(new InventoryScopeReference { Id = company, TenantId = tenant, CompanyId = company, GenerationId = ProjectionGenerations.Legacy, Kind = "Company", Code = "LIVE-CORRUPT", Name = "Wrong", Version = 999, ModifiedAt = new DateTimeOffset(stamp) }); await db.SaveChangesAsync();
            var runtime = sp.GetRequiredService<ProjectionEpochRuntime>(); var frozen = sp.GetRequiredService<FrozenExportCoordinator>();
            var participants = universal ? ProjectionFenceDrainCoordinator.RequiredParticipants(sp) : new ProjectionParticipant[] { new(Owner, RebuildProofs.Digest([]), 2), new("Finance.Common", RebuildProofs.Digest([]), 0, true), new("Inventory.Items", RebuildProofs.Digest([]), 10) };
            await runtime.BeginAsync(op, tenant, generation, participants);
            foreach (var participant in participants) await runtime.PrepareStandbyAsync(op, participant.Owner, 1);
            if (universal)
            { var drained = await Services.GetRequiredService<ProjectionFenceDrainCoordinator>().FenceAllAndDrainAsync(op, 1); Assert.Equal(ProjectionFenceDrainState.Drained, drained.State); Assert.NotNull(drained.Evidence); }
            else foreach (var publisher in new[] { "Finance.Common", "Inventory.Items" })
            { var token = await runtime.FenceAsync(op, publisher, 1); await frozen.DrainAsync(op, publisher, 1, token, tenant); }
            await frozen.FreezeAsync(new(op, finance, tenant, "Finance.Common", generation, 1)); await frozen.FreezeAsync(new(op, items, tenant, "Inventory.Items", generation, 1));
            var request = new SealProjectionDatasetRequest(op, tenant, generation, Owner, 1,
                [new("Finance.Common", typeof(ScopeReferenceChangedV1), "Scope", finance, ProjectionImportKind.AuthoritativeFrozen), new("Inventory.Items", typeof(PartChangedV1), "Part", items, ProjectionImportKind.AuthoritativeFrozen)], 0);
            var dataset = await sp.GetRequiredService<ProjectionDatasetCoordinator>().SealAsync(request);
            return new(op, tenant, generation, finance, items, dataset, request);
        }
        public async Task Import(Prepared p)
        {
            await Replay.DispatchFrozenBatchAsync(new(p.Operation, Owner, p.Tenant, p.Generation, 1, p.FinanceExport, ProjectionImportKind.AuthoritativeFrozen));
            await Replay.DispatchFrozenBatchAsync(new(p.Operation, Owner, p.Tenant, p.Generation, 1, p.ItemsExport, ProjectionImportKind.AuthoritativeFrozen));
            await Replay.ReplayLogBatchAsync(new(p.Operation, Owner, p.Tenant, p.Generation, 1, p.Dataset.Binding.Head, p.Dataset.FrozenHead));
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); await Keeper.DisposeAsync(); }
    }
}
