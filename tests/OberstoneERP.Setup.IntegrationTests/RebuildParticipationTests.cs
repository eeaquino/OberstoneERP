using System.Text;
using System.Text.Json;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Finite protocol contracts only; these fixtures do not advertise real owner hooks.</summary>
public sealed class RebuildParticipationTests
{
    private static string Hash(string value) => RebuildProofs.Digest(Encoding.UTF8.GetBytes(value));
    private static RebuildSourceType Source(string owner, string name) => new(
        $"OberstoneERP.Modules.{owner}.Contracts.{name}", owner + ".Contracts",
        $"OberstoneERP.Modules.{owner}.Contracts.{name}, {owner}.Contracts");
    private static RebuildManifest Consumer() => new("Inventory.Items",
        [new("OberstoneERP.Modules.Inventory.Items.ReferenceProjection", "ReferenceV1", "ReferenceV1, Contracts", RebuildHandlerRole.Projection)],
        Sources: [Source("Inventory.Items", "ItemReferenceChangedV1")]);
    private static RebuildManifest SourceOnly() => new("Finance.Common", [], RebuildParticipantKind.SourceOnly,
        [Source("Finance.Common", "BootstrapReferenceChangedV1"), Source("Finance.Common", "ScopeReferenceChangedV1")]);
    private static RebuildBinding Binding(RebuildManifest manifest)
    {
        var generation = Guid.NewGuid();
        return new(Guid.NewGuid(), generation, Guid.NewGuid(), RebuildMode.TenantGlobalCatalog,
            manifest.Owner, manifest.Hash(), Guid.NewGuid(), generation, 7, 0, 1);
    }

    private sealed class Fixture
    {
        public RebuildManifest Manifest { get; } = Consumer();
        public RebuildBinding Binding { get; }
        public Guid Dataset { get; } = Guid.NewGuid();
        public ExpectedProjectionEvidence Expected { get; }
        public PrepareRebuildProof Prepare { get; }
        public ExportRebuildProof Export { get; }
        public ReplayRebuildProof Replay { get; }
        public Fixture(int sourceCount = 2, int expectedCount = 6)
        {
            Binding = RebuildParticipationTests.Binding(Manifest);
            // Expected evidence is constructed from source identities and the declared transform,
            // independently of the observed proof. Identity and three-facet fanout are genuine fixtures.
            var sourceRows = Enumerable.Range(1, sourceCount).Select(i => $"source-{i}").ToArray();
            var expectedRows = expectedCount == sourceCount ? sourceRows :
                sourceRows.SelectMany(source => new[] { "sku", "category", "tax" }.Select(facet => source + ":" + facet)).ToArray();
            Assert.Equal(expectedCount, expectedRows.Length);
            var sourceDigest = RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(sourceRows));
            var expectedDigest = RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(expectedRows));
            Expected = new(Binding, Dataset, Manifest.SourceHash(), Binding.InitialHead, Manifest.ProjectionHash(), expectedRows.Length, expectedDigest);
            Prepare = new(Binding, Binding.Generation, Binding.Generation);
            Export = new(Binding, Dataset, 3, sourceRows.Length, sourceDigest, Manifest.SourceHash(), Guid.NewGuid());
            Replay = new(Binding, Dataset, 3, Binding.InitialHead, expectedCount, Export.SnapshotDigest,
                Binding.Generation, Binding.Generation, Expected);
        }
        public RebuildContext Context(RebuildStage stage, ExpectedProjectionEvidence? expected = null) => new(Binding, stage, 0, 100,
            stage == RebuildStage.Replay ? [Prepare, Export] : [Prepare, Export, Replay], Manifest, expected ?? Expected);
        public VerifyRebuildProof Verify => new(Binding, Expected.ExpectedRowCount, Expected.ExpectedDigest, Expected.ExpectedDigest, Binding.InitialHead);
    }

    [Fact]
    public void ExplicitSourceOnlyHasTwoPublisherContractsAndZeroHandlers()
    {
        var manifest = SourceOnly();
        Assert.Empty(manifest.Handlers);
        Assert.Equal(2, manifest.Sources!.Count);
        Assert.True(RebuildProofs.IsDigest(manifest.Hash()));
        Assert.NotEqual(manifest.SourceHash(), manifest.ProjectionHash());
        var roundtrip = JsonSerializer.Deserialize<RebuildManifest>(JsonSerializer.Serialize(manifest))!;
        Assert.Equal(manifest.Hash(), roundtrip.Hash());
    }

    [Fact]
    public void LegacyNonEmptyManifestRetainsPersistedHashIdentity()
    {
        var manifest = Consumer() with { Sources = null };
        var expected = RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(new { manifest.Owner, manifest.Handlers }));
        Assert.Equal(expected, manifest.Hash());
        Assert.Equal(RebuildParticipantKind.SourceAndConsumer, manifest.Kind);
    }

    [Theory]
    [InlineData(RebuildParticipantKind.SourceAndConsumer)]
    [InlineData(RebuildParticipantKind.ConsumerOnly)]
    public void EmptyConsumerManifestCannotPretendToBeSourceOnly(RebuildParticipantKind kind) =>
        Assert.Throws<InvalidOperationException>(() => new RebuildManifest("Finance.Common", [], kind).Hash());

    [Fact]
    public void SourceOnlyRejectsEmptyForeignPublisherOrAssemblyAndDummyHandler()
    {
        var manifest = SourceOnly();
        foreach (var invalid in new[]
        {
            manifest with { Sources = [] },
            manifest with { Sources = [Source("Inventory.Items", "ItemReferenceChangedV1")] },
            manifest with { Sources = [manifest.Sources![0] with { AssemblyName = "Arbitrary" }] },
            manifest with { Sources = [manifest.Sources![0] with { SerializationTypeName = "Arbitrary, System.Private.CoreLib" }] },
            manifest with { Handlers = [new("OberstoneERP.Modules.Finance.Common.Dummy", "Event", "Event", RebuildHandlerRole.Projection)] }
        }) Assert.Throws<InvalidOperationException>(() => invalid.Hash());
    }

    [Fact]
    public void ConsumerOnlyBindsForeignDatasetWithoutInventingOwnPublisher()
    {
        var manifest = Consumer() with { Kind = RebuildParticipantKind.ConsumerOnly, Sources = [] };
        var binding = Binding(manifest);
        var sourceManifest = SourceOnly().SourceHash();
        var export = new ExportRebuildProof(binding, Guid.NewGuid(), 3, 2, Hash("foreign facts"), sourceManifest);
        var expected = new ExpectedProjectionEvidence(binding, export.ExportId, sourceManifest, 7, manifest.ProjectionHash(), 4, Hash("filtered foreign projection"));
        var prepare = new PrepareRebuildProof(binding, binding.Generation, binding.Generation);
        var replay = new ReplayRebuildProof(binding, export.ExportId, 3, 7, 4, export.SnapshotDigest,
            binding.Generation, binding.Generation, expected);
        var context = new RebuildContext(binding, RebuildStage.Replay, 0, 100, [prepare, export], manifest, expected);
        RebuildProofs.Validate(context, new(0, true, replay));
        RebuildProofs.Validate(context with { Stage = RebuildStage.Verify, PreviousProofs = [prepare, export, replay] },
            new(0, true, new VerifyRebuildProof(binding, 4, expected.ExpectedDigest, expected.ExpectedDigest, 7)));
        Assert.Throws<InvalidOperationException>(() => (manifest with { Sources = [Source("Inventory.Items", "OwnPublisherV1")] }).Hash());
    }

    [Fact]
    public void SourceOnlyRemovesOnlyConsumerCapabilities()
    {
        var capabilities = new RebuildCapabilities(true, false, true, false, false, false, true, true, true, true, true);
        Assert.Empty(capabilities.Missing(RebuildParticipantKind.SourceOnly));
        Assert.Equal(4, capabilities.Missing().Count);
        var missing = capabilities with { WriteFence = false, FrozenExport = false, OutboxDrain = false, GateRelease = false };
        Assert.Equal(new[] { "FrozenExport", "WriteFence", "OutboxDrain", "GateRelease" }, missing.Missing(RebuildParticipantKind.SourceOnly));
    }

    [Fact]
    public void FanoutProjectionExpectedCountAndDigestAreNotSourceCountAndDigest()
    {
        var fixture = new Fixture();
        Assert.NotEqual(fixture.Export.RowCount, fixture.Verify.RowCount);
        Assert.NotEqual(fixture.Export.SnapshotDigest, fixture.Verify.ExpectedDigest);
        RebuildProofs.Validate(fixture.Context(RebuildStage.Replay), new(0, true, fixture.Replay));
        RebuildProofs.Validate(fixture.Context(RebuildStage.Verify), new(0, true, fixture.Verify));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Verify),
            new(0, true, fixture.Verify with { RowCount = fixture.Export.RowCount, ExpectedDigest = fixture.Export.SnapshotDigest, ActualDigest = fixture.Export.SnapshotDigest })));
    }

    [Fact]
    public void LegacyIdentityFixtureMustExplicitlyBindIndependentExpectedEvidence()
    {
        var fixture = new Fixture(2, 2);
        Assert.Equal(fixture.Export.RowCount, fixture.Verify.RowCount);
        RebuildProofs.Validate(fixture.Context(RebuildStage.Verify), new(0, true, fixture.Verify));
        var context = fixture.Context(RebuildStage.Verify) with { ExpectedProjectionEvidence = null };
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, fixture.Verify)));
        context = fixture.Context(RebuildStage.Verify) with { PreviousProofs = [fixture.Prepare, fixture.Export, fixture.Replay with { ExpectedProjectionEvidence = null }] };
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, fixture.Verify)));
    }

    [Fact]
    public void DatasetWatermarkManifestAndClaimTamperingRejectsBoundExpectations()
    {
        var fixture = new Fixture();
        foreach (var altered in new[]
        {
            fixture.Expected with { DatasetId = Guid.NewGuid() },
            fixture.Expected with { Watermark = 8 },
            fixture.Expected with { SourceManifestDigest = Hash("wrong publisher manifest") },
            fixture.Expected with { ProjectionManifestDigest = Hash("wrong handlers") },
            fixture.Expected with { Binding = fixture.Binding with { ClaimNumber = 2 } },
            fixture.Expected with { Binding = fixture.Binding with { Owner = "Finance.Common" } },
            fixture.Expected with { Binding = fixture.Binding with { TenantId = Guid.NewGuid() } }
        })
        {
            Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Replay, altered),
                new(0, true, fixture.Replay with { ExpectedProjectionEvidence = altered })));
            Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Verify, altered), new(0, true, fixture.Verify)));
        }
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Verify),
            new(0, true, fixture.Verify with { ActualDigest = Hash("observed different rows") })));
    }

    [Fact]
    public void RetryKeepsExpectedIdentityImmutableAndClaimsMonotonic()
    {
        var fixture = new Fixture();
        var context = fixture.Context(RebuildStage.Verify) with { Binding = fixture.Binding with { ClaimNumber = 3 } };
        RebuildProofs.Validate(context, new(0, true, fixture.Verify with { Binding = context.Binding }));
        var changed = fixture.Expected with { Binding = fixture.Binding with { ClaimNumber = 2 } };
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context with { ExpectedProjectionEvidence = changed },
            new(0, true, fixture.Verify with { Binding = context.Binding })));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context with
        { PreviousProofs = [fixture.Prepare with { Binding = fixture.Binding with { ClaimNumber = 2 } }, fixture.Export, fixture.Replay] },
            new(0, true, fixture.Verify with { Binding = context.Binding })));
    }

    [Fact]
    public void SourceOnlySkipRequiresAuthenticatedRoleAndCannotSkipGenuineExportFenceDrainRelease()
    {
        var manifest = SourceOnly();
        var binding = Binding(manifest);
        var prepare = new SourceOnlyRebuildProof(binding, RebuildStage.Prepare, manifest.SourceHash(), SourceOnlyStageReason.NoConsumerProjectionManifest);
        var context = new RebuildContext(binding, RebuildStage.Prepare, 0, 100, [], manifest);
        RebuildProofs.Validate(context, new(0, true, prepare));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context with { Manifest = null }, new(0, true, prepare)));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
            prepare with { Binding = binding with { Owner = "Inventory.Items" } })));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
            new PrepareRebuildProof(binding, binding.Generation, binding.Generation))));
        context = context with { Stage = RebuildStage.Export, PreviousProofs = [prepare] };
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, prepare with { ApplicableStage = RebuildStage.Export })));
        var export = new ExportRebuildProof(binding, Guid.NewGuid(), 3, 2, Hash("facts"), manifest.SourceHash(), Guid.NewGuid());
        RebuildProofs.Validate(context, new(0, true, export));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, export with { FreezeToken = Guid.Empty })));
        foreach (var stage in new[] { RebuildStage.Fence, RebuildStage.Drain, RebuildStage.Release })
            Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context with { Stage = stage },
                new(0, true, prepare with { ApplicableStage = stage })));
    }

    [Fact]
    public void ConsumerCannotUseEmptyGenericOrTypedSourceOnlyProof()
    {
        var fixture = new Fixture();
        var skip = new SourceOnlyRebuildProof(fixture.Binding, RebuildStage.Verify, fixture.Manifest.SourceHash(), SourceOnlyStageReason.NoConsumerProjectionManifest);
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Verify), new(0, true, skip)));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Verify), new(0, true, null)));
    }

    [Fact]
    public void SourceOnlyFullSequenceRequiresPublicationEvidenceButNeverProjectionReceipts()
    {
        var manifest = SourceOnly();
        var b = Binding(manifest);
        var gate = Guid.NewGuid();
        var prior = new List<RebuildProof>();
        foreach (var stage in Enum.GetValues<RebuildStage>())
        {
            b = b with { CutoverHead = stage >= RebuildStage.Deltas ? 9 : 0, FinalHead = stage >= RebuildStage.CatchUp ? 11 : 0 };
            var context = new RebuildContext(b, stage, 0, 100, prior.ToArray(), manifest);
            RebuildProof proof = stage switch
            {
                RebuildStage.Export => new ExportRebuildProof(b, Guid.NewGuid(), 3, 2, Hash("facts"), manifest.SourceHash(), Guid.NewGuid()),
                RebuildStage.Fence => new FenceRebuildProof(b, gate, 9, 0),
                RebuildStage.Drain => new DrainRebuildProof(b, gate, 9, 0, 9),
                RebuildStage.Release => new ReleaseRebuildProof(b, gate, b.NewEpoch, 11, 1, 0),
                _ => new SourceOnlyRebuildProof(b, stage, manifest.SourceHash(), SourceOnlyStageReason.NoConsumerProjectionManifest,
                    stage >= RebuildStage.Deltas ? gate : Guid.Empty, stage == RebuildStage.CatchUp ? 11 : stage >= RebuildStage.Deltas ? 9 : 0)
            };
            RebuildProofs.Validate(context, new(0, true, proof));
            Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
                proof with { Binding = b with { Owner = "Inventory.Items" } })));
            if (stage is RebuildStage.Export or RebuildStage.Fence or RebuildStage.Drain or RebuildStage.Release)
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
                    new SourceOnlyRebuildProof(b, stage, manifest.SourceHash(), SourceOnlyStageReason.NoConsumerProjectionManifest))));
            if (proof is ReleaseRebuildProof release)
            {
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, release with { GateToken = Guid.NewGuid() })));
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, release with { RemainingGateCount = 1 })));
            }
            if (proof is FenceRebuildProof fence)
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, fence with { ActiveWriters = 1 })));
            if (proof is DrainRebuildProof drain)
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, drain with { PendingOutboxCount = 1 })));
            if (proof is SourceOnlyRebuildProof source && stage >= RebuildStage.Deltas)
            {
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, source with { PendingPublicationCount = 1 })));
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, source with { GateToken = Guid.NewGuid() })));
            }
            prior.Add(proof);
            Assert.Equal(RebuildProofs.Canonical(proof), RebuildProofs.Canonical(JsonSerializer.Deserialize<RebuildProof>(RebuildProofs.Canonical(proof))!));
        }
        Assert.DoesNotContain(prior, p => p is PrepareRebuildProof or ReplayRebuildProof or VerifyRebuildProof);
    }

    [Fact]
    public void ProofRuntimeTypeCannotBeRelabelledAsAnotherStage()
    {
        var fixture = new Fixture();
        var prepareRelabelled = fixture.Prepare with { Stage = RebuildStage.Verify };
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(fixture.Context(RebuildStage.Verify), new(0, true, prepareRelabelled)));
        var prior = fixture.Context(RebuildStage.Verify) with
        { PreviousProofs = [fixture.Prepare, fixture.Export, fixture.Prepare with { Stage = RebuildStage.Replay }] };
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(prior, new(0, true, fixture.Verify)));
    }

    [Fact]
    public void DeltaExpectationMustBeIndependentlyBoundToCutoverWatermark()
    {
        var fixture = new Fixture();
        var b = fixture.Binding with { CutoverHead = 9 };
        var gate = Guid.NewGuid();
        var expected = fixture.Expected with { Binding = b, Watermark = 9, ExpectedRowCount = 8, ExpectedDigest = Hash("delta reconstruction") };
        RebuildProof[] prior = [fixture.Prepare, fixture.Export, fixture.Replay, fixture.Verify,
            new FenceRebuildProof(fixture.Binding, gate, 9, 0), new DrainRebuildProof(fixture.Binding, gate, 9, 0, 9)];
        var context = new RebuildContext(b, RebuildStage.Deltas, 0, 100, prior, fixture.Manifest, expected);
        var delta = new DeltaRebuildProof(b, gate, 9, 8, 8, expected.ExpectedDigest, expected.ExpectedDigest, expected);
        RebuildProofs.Validate(context, new(0, true, delta));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, delta with { ExpectedProjectionEvidence = null })));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
            delta with { ExpectedRowCount = 0, ActualRowCount = 0, ExpectedDigest = Hash("observed"), ActualDigest = Hash("observed") })));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context with { ExpectedProjectionEvidence = fixture.Expected },
            new(0, true, delta with { ExpectedProjectionEvidence = fixture.Expected })));
    }

    [Fact]
    public void CutoverProofOnlyPreparesEpochAndLegacyVisibleCutoverIsRejected()
    {
        var fixture = new Fixture();
        var b = fixture.Binding with { CutoverHead = 9 };
        var gate = Guid.NewGuid();
        RebuildProof[] prior = [fixture.Prepare, fixture.Export, fixture.Replay, fixture.Verify,
            new FenceRebuildProof(fixture.Binding, gate, 9, 0), new DrainRebuildProof(fixture.Binding, gate, 9, 0, 9),
            new DeltaRebuildProof(b, gate, 9, 6, 6, fixture.Expected.ExpectedDigest, fixture.Expected.ExpectedDigest)];
        var context = new RebuildContext(b, RebuildStage.Cutover, 0, 100, prior, fixture.Manifest);
        var prepared = new PreparedCutoverRebuildProof(b, gate, b.OldEpoch, b.NewEpoch, 9);
        RebuildProofs.Validate(context, new(0, true, prepared));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
            new CutoverRebuildProof(b, gate, b.OldEpoch, b.NewEpoch, 9))));
        Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true,
            prepared with { PreparedEpoch = b.OldEpoch })));
        Assert.Equal(4, RebuildInfrastructureBridge.Required.Count);
        Assert.Equal("RequiredInfrastructureBridgeNotWired", RebuildInfrastructureBridge.MissingReason);
    }
}
