using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OberstoneERP.Setup;

public enum RebuildStage { Prepare, Export, Replay, Verify, Fence, Drain, Deltas, Cutover, CatchUp, Release }
public enum RebuildHandlerRole { Projection, Command, Saga }
public enum RebuildMode { TenantGlobalCatalog }

public sealed record RebuildHandler(string HandlerType, string EventType, string SerializationTypeName,
    RebuildHandlerRole Role);

/// <summary>Explicit, closed owner registration, never assembly-wide replay discovery or name heuristics.</summary>
public sealed record RebuildManifest(string Owner, IReadOnlyList<RebuildHandler> Handlers,
    RebuildParticipantKind Kind = RebuildParticipantKind.SourceAndConsumer,
    IReadOnlyList<RebuildSourceType>? Sources = null)
{
    public string SourceHash()
    {
        if (string.IsNullOrWhiteSpace(Owner) || Owner.Length > 120 || !Enum.IsDefined(Kind))
            throw new InvalidOperationException("Invalid publisher manifest.");
        var sources = (Sources ?? []).OrderBy(x => x.EventType, StringComparer.Ordinal).ToArray();
        var prefix = "OberstoneERP.Modules." + Owner + ".Contracts.";
        if (sources.Length > 256 || (Kind == RebuildParticipantKind.SourceOnly && sources.Length == 0) ||
            (Kind == RebuildParticipantKind.ConsumerOnly && sources.Length != 0) ||
            sources.DistinctBy(x => x.EventType).Count() != sources.Length || sources.Any(x =>
                string.IsNullOrWhiteSpace(x.EventType) || x.EventType.Length > 512 ||
                !x.EventType.StartsWith(prefix, StringComparison.Ordinal) ||
                x.AssemblyName != Owner + ".Contracts" ||
                (x.SerializationTypeName != x.EventType && x.SerializationTypeName != x.EventType + ", " + x.AssemblyName)))
            throw new InvalidOperationException("Only explicitly whitelisted owner publisher contracts are exportable.");
        return RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(new { Owner, Sources = sources }));
    }

    public string ProjectionHash() => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(new
    {
        Owner, Handlers = Handlers.OrderBy(x => x.HandlerType, StringComparer.Ordinal).ThenBy(x => x.EventType, StringComparer.Ordinal).ToArray()
    }));

    public string Hash()
    {
        if (string.IsNullOrWhiteSpace(Owner) || Owner.Length > 120 || Handlers.Count > 256 || !Enum.IsDefined(Kind) ||
            (Kind == RebuildParticipantKind.SourceOnly ? Handlers.Count != 0 : Handlers.Count == 0))
            throw new InvalidOperationException("Invalid rebuild manifest.");
        var sourceHash = SourceHash();
        var ordered = Handlers.OrderBy(x => x.HandlerType, StringComparer.Ordinal)
            .ThenBy(x => x.EventType, StringComparer.Ordinal).ToArray();
        if (ordered.DistinctBy(x => (x.HandlerType, x.EventType)).Count() != ordered.Length || ordered.Any(x =>
            x.Role != RebuildHandlerRole.Projection || !x.HandlerType.StartsWith("OberstoneERP.Modules." + Owner + ".", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(x.EventType) || string.IsNullOrWhiteSpace(x.SerializationTypeName) ||
            x.HandlerType.Length > 512 || x.EventType.Length > 512 || x.SerializationTypeName.Length > 1024))
            throw new InvalidOperationException("Only explicitly registered owner projection handlers are rebuildable.");
        // Preserve persisted legacy identity; explicit participation/source registration is a new identity.
        if (Kind == RebuildParticipantKind.SourceAndConsumer && Sources is null) return ProjectionHash();
        return RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(new { Owner, Kind, SourceManifestDigest = sourceHash, Handlers = ordered }));
    }
}

public sealed record RebuildCapabilities(bool IndependentTransactions, bool ShadowEpoch, bool FrozenExport,
    bool BoundedReplay, bool GenerationReceipts, bool GenerationSourceGuards, bool WriteFence,
    bool OutboxDrain, bool EpochCompareAndSwap, bool FinalCatchUp, bool GateRelease)
{
    public IReadOnlyList<string> Missing(RebuildParticipantKind kind = RebuildParticipantKind.SourceAndConsumer) => new[]
    {
        (IndependentTransactions, nameof(IndependentTransactions)), (ShadowEpoch, nameof(ShadowEpoch)),
        (FrozenExport, nameof(FrozenExport)), (BoundedReplay, nameof(BoundedReplay)),
        (GenerationReceipts, nameof(GenerationReceipts)), (GenerationSourceGuards, nameof(GenerationSourceGuards)),
        (WriteFence, nameof(WriteFence)), (OutboxDrain, nameof(OutboxDrain)),
        (EpochCompareAndSwap, nameof(EpochCompareAndSwap)), (FinalCatchUp, nameof(FinalCatchUp)), (GateRelease, nameof(GateRelease))
    }.Where(x => !x.Item1 && !(kind == RebuildParticipantKind.SourceOnly &&
        x.Item2 is nameof(ShadowEpoch) or nameof(BoundedReplay) or nameof(GenerationReceipts) or nameof(GenerationSourceGuards)))
        .Select(x => x.Item2).ToArray();
}

/// <summary>
/// A publisher and projection-only consumer boundary, with explicit source-only participation.
/// Implementations resolve their OWN storage in the worker's independent
/// scope, never request DbContext/entities. Each call is a bounded, durable, idempotent step keyed by
/// operation/generation/stage/cursor. Owner-local fencing rejects older ClaimNumber values; cancellation
/// must terminate the call before returning. Old projections stay usable until the epoch CAS.
/// Snapshot rows, event payloads, receipt deletion and source-version reset never cross this interface.
/// Owners replay only the closed manifest, with fresh owner-local generation receipts AND source guards.
/// Original consumer offsets and command/saga handlers must never be reset or replayed.
/// </summary>
public interface IModuleRebuild
{
    RebuildManifest Manifest { get; }
    RebuildCapabilities Capabilities { get; }
    Task<RebuildStepResult> ExecuteAsync(RebuildContext context, CancellationToken cancellationToken);
}

public sealed record RebuildBinding(Guid OperationId, Guid Generation, Guid TenantId, RebuildMode Mode,
    string Owner, string ManifestHash, Guid OldEpoch, Guid NewEpoch, long InitialHead, long CutoverHead,
    long ClaimNumber, long FinalHead = 0);

public sealed record RebuildContext(RebuildBinding Binding, RebuildStage Stage, long Cursor, int BatchSize,
    IReadOnlyList<RebuildProof> PreviousProofs, RebuildManifest? Manifest = null,
    ExpectedProjectionEvidence? ExpectedProjectionEvidence = null)
{
    public bool ProjectionOnly => true;
}

public sealed record RebuildStepResult(long NextCursor, bool StageComplete, RebuildProof? Proof,
    string? MissingCapability = null);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "proofKind")]
[JsonDerivedType(typeof(PrepareRebuildProof), "prepare")]
[JsonDerivedType(typeof(ExportRebuildProof), "export")]
[JsonDerivedType(typeof(ReplayRebuildProof), "replay")]
[JsonDerivedType(typeof(VerifyRebuildProof), "verify")]
[JsonDerivedType(typeof(FenceRebuildProof), "fence")]
[JsonDerivedType(typeof(DrainRebuildProof), "drain")]
[JsonDerivedType(typeof(DeltaRebuildProof), "deltas")]
[JsonDerivedType(typeof(CutoverRebuildProof), "cutover")]
[JsonDerivedType(typeof(CatchUpRebuildProof), "catchup")]
[JsonDerivedType(typeof(ReleaseRebuildProof), "release")]
[JsonDerivedType(typeof(SourceOnlyRebuildProof), "sourceOnly")]
[JsonDerivedType(typeof(PreparedCutoverRebuildProof), "preparedCutover")]
public abstract record RebuildProof(RebuildBinding Binding, RebuildStage Stage);
public sealed record PrepareRebuildProof(RebuildBinding Binding, Guid ReceiptGeneration, Guid SourceGuardGeneration)
    : RebuildProof(Binding, RebuildStage.Prepare);
public sealed record ExportRebuildProof(RebuildBinding Binding, Guid ExportId, long CapturedSourceHead,
    long RowCount, string SnapshotDigest, string? SourceManifestDigest = null, Guid FreezeToken = default)
    : RebuildProof(Binding, RebuildStage.Export);
public sealed record ReplayRebuildProof(RebuildBinding Binding, Guid ExportId, long CapturedSourceHead,
    long LogThrough, long SnapshotRowsApplied, string SnapshotDigest, Guid ReceiptGeneration,
    Guid SourceGuardGeneration, ExpectedProjectionEvidence? ExpectedProjectionEvidence = null)
    : RebuildProof(Binding, RebuildStage.Replay);
public sealed record VerifyRebuildProof(RebuildBinding Binding, long RowCount, string ExpectedDigest,
    string ActualDigest, long VerifiedThrough) : RebuildProof(Binding, RebuildStage.Verify);
public sealed record FenceRebuildProof(RebuildBinding Binding, Guid GateToken, long FencedSourceHead,
    long ActiveWriters) : RebuildProof(Binding, RebuildStage.Fence);
public sealed record DrainRebuildProof(RebuildBinding Binding, Guid GateToken, long FencedSourceHead,
    long PendingOutboxCount, long PublishedLogHead) : RebuildProof(Binding, RebuildStage.Drain);
public sealed record DeltaRebuildProof(RebuildBinding Binding, Guid GateToken, long AppliedThrough,
    long ExpectedRowCount, long ActualRowCount, string ExpectedDigest, string ActualDigest,
    ExpectedProjectionEvidence? ExpectedProjectionEvidence = null)
    : RebuildProof(Binding, RebuildStage.Deltas);
public sealed record CutoverRebuildProof(RebuildBinding Binding, Guid GateToken, Guid ComparedEpoch,
    Guid ActiveEpoch, long AppliedThrough) : RebuildProof(Binding, RebuildStage.Cutover);
public sealed record CatchUpRebuildProof(RebuildBinding Binding, Guid GateToken, Guid ActiveEpoch,
    long CapturedHead, long AppliedThrough, long PendingDeliveryCount)
    : RebuildProof(Binding, RebuildStage.CatchUp);
public sealed record ReleaseRebuildProof(RebuildBinding Binding, Guid GateToken, Guid ActiveEpoch,
    long CatchUpHead, long ReleasedGateCount, long RemainingGateCount)
    : RebuildProof(Binding, RebuildStage.Release);

/// <summary>Canonical evidence validation is independent of EF and never accepts a manual success flag.</summary>
public static class RebuildProofs
{
    public static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    public static string Canonical(RebuildProof proof) => JsonSerializer.Serialize<RebuildProof>(proof);
    public static bool IsDigest(string? value) => value is { Length: 64 } && value.All(x => x is >= '0' and <= '9' or >= 'A' and <= 'F');

    private static RebuildStage TypedStage(RebuildProof proof) => proof switch
    {
        PrepareRebuildProof => RebuildStage.Prepare, ExportRebuildProof => RebuildStage.Export,
        ReplayRebuildProof => RebuildStage.Replay, VerifyRebuildProof => RebuildStage.Verify,
        FenceRebuildProof => RebuildStage.Fence, DrainRebuildProof => RebuildStage.Drain,
        DeltaRebuildProof => RebuildStage.Deltas, PreparedCutoverRebuildProof => RebuildStage.Cutover,
        CatchUpRebuildProof => RebuildStage.CatchUp, ReleaseRebuildProof => RebuildStage.Release,
        SourceOnlyRebuildProof p => p.ApplicableStage,
        _ => throw new InvalidOperationException("Unsupported owner proof; cutover is prepared only.")
    };

    public static void Validate(RebuildContext context, RebuildStepResult result)
    {
        var expected = context.Binding;
        var manifest = context.Manifest;
        if (manifest is not null && (manifest.Owner != expected.Owner || manifest.Hash() != expected.ManifestHash)) Invalid();
        var sourceOnly = manifest?.Kind == RebuildParticipantKind.SourceOnly;
        bool SourceOnlyStage(RebuildStage stage) => stage is RebuildStage.Prepare or RebuildStage.Replay or
            RebuildStage.Verify or RebuildStage.Deltas or RebuildStage.Cutover or RebuildStage.CatchUp;
        if (!Enum.IsDefined(context.Stage) || context.Cursor < 0 || context.BatchSize is < 1 or > 1000 ||
            context.Cursor > long.MaxValue - context.BatchSize || expected.InitialHead < 0 ||
            !Enum.IsDefined(expected.Mode) || string.IsNullOrWhiteSpace(expected.Owner) || expected.NewEpoch != expected.Generation ||
            (context.Stage < RebuildStage.Deltas ? expected.CutoverHead != 0 : expected.CutoverHead < expected.InitialHead) ||
            (context.Stage < RebuildStage.CatchUp ? expected.FinalHead != 0 : expected.FinalHead < expected.CutoverHead) ||
            expected.OperationId == Guid.Empty || expected.Generation == Guid.Empty || expected.TenantId == Guid.Empty ||
            expected.ClaimNumber <= 0 || !IsDigest(expected.ManifestHash) ||
            context.PreviousProofs.Count != (int)context.Stage ||
            context.PreviousProofs.Select(x => x.Stage).Distinct().Count() != (int)context.Stage) Invalid();
        long priorClaim = 0;
        foreach (var prior in context.PreviousProofs.OrderBy(x => x.Stage))
        {
            if (prior.Stage != TypedStage(prior) || (prior is SourceOnlyRebuildProof) != (sourceOnly && SourceOnlyStage(prior.Stage))) Invalid();
            if (prior is SourceOnlyRebuildProof skipped && (skipped.Reason != SourceOnlyStageReason.NoConsumerProjectionManifest ||
                skipped.SourceManifestDigest != manifest!.SourceHash())) Invalid();
            var identity = prior.Binding;
            if (identity.ClaimNumber < priorClaim) Invalid();
            priorClaim = identity.ClaimNumber;
            if (prior.Stage >= context.Stage || identity.OperationId != expected.OperationId ||
                identity.Generation != expected.Generation || identity.TenantId != expected.TenantId ||
                identity.Owner != expected.Owner || identity.Mode != expected.Mode ||
                identity.ManifestHash != expected.ManifestHash || identity.OldEpoch != expected.OldEpoch ||
                identity.NewEpoch != expected.NewEpoch || identity.InitialHead != expected.InitialHead ||
                identity.ClaimNumber <= 0 || identity.ClaimNumber > expected.ClaimNumber ||
                identity.CutoverHead != (prior.Stage < RebuildStage.Deltas ? 0 : expected.CutoverHead) ||
                identity.FinalHead != (prior.Stage < RebuildStage.CatchUp ? 0 : expected.FinalHead)) Invalid();
        }
        if (result.NextCursor < context.Cursor || result.NextCursor > context.Cursor + context.BatchSize ||
            (!result.StageComplete && result.NextCursor == context.Cursor)) Invalid();
        if (!result.StageComplete)
        {
            if (result.Proof is not null) Invalid();
            return;
        }
        var proof = result.Proof;
        if (proof is null || proof.Stage != context.Stage || proof.Stage != TypedStage(proof)) { Invalid(); return; }
        var binding = proof.Binding;
        if (binding.OperationId != expected.OperationId || binding.Generation != expected.Generation ||
            binding.TenantId != expected.TenantId || binding.Mode != expected.Mode || binding.Owner != expected.Owner ||
            binding.ManifestHash != expected.ManifestHash || binding.NewEpoch != expected.Generation ||
            binding.InitialHead != expected.InitialHead || binding.CutoverHead != expected.CutoverHead ||
            binding.ClaimNumber != expected.ClaimNumber || binding.FinalHead != expected.FinalHead || binding.OldEpoch == Guid.Empty ||
            binding.OldEpoch == binding.NewEpoch || (context.Stage != RebuildStage.Prepare && binding.OldEpoch != expected.OldEpoch)) Invalid();
        T Prior<T>() where T : RebuildProof => context.PreviousProofs.OfType<T>().SingleOrDefault()
            ?? throw new InvalidOperationException("Missing prior owner proof.");
        bool SameGate(Guid token) => token != Guid.Empty && token == Prior<FenceRebuildProof>().GateToken;
        if ((proof is SourceOnlyRebuildProof) != (sourceOnly && SourceOnlyStage(context.Stage))) Invalid();
        ExpectedProjectionEvidence Expected(ExpectedProjectionEvidence? supplied, long watermark)
        {
            var evidence = context.ExpectedProjectionEvidence;
            var frozen = Prior<ExportRebuildProof>();
            if (evidence is null || supplied is null || evidence.Identity != supplied.Identity ||
                evidence.DatasetId != frozen.ExportId || !IsDigest(frozen.SourceManifestDigest) ||
                evidence.SourceManifestDigest != frozen.SourceManifestDigest ||
                evidence.Watermark != watermark || evidence.ExpectedRowCount < 0 || !IsDigest(evidence.ExpectedDigest) ||
                evidence.ProjectionManifestDigest != (manifest?.ProjectionHash() ?? binding.ManifestHash))
                throw new InvalidOperationException("Missing independently bound expected projection evidence.");
            var identity = evidence.Binding;
            if (identity.OperationId != binding.OperationId || identity.Generation != binding.Generation ||
                identity.TenantId != binding.TenantId || identity.Owner != binding.Owner || identity.Mode != binding.Mode ||
                identity.ManifestHash != binding.ManifestHash || identity.OldEpoch != binding.OldEpoch ||
                identity.NewEpoch != binding.NewEpoch || identity.InitialHead != binding.InitialHead ||
                identity.CutoverHead != (watermark == binding.InitialHead && context.Stage < RebuildStage.Deltas ? 0 : binding.CutoverHead) ||
                identity.FinalHead != 0 || identity.ClaimNumber <= 0 || identity.ClaimNumber > binding.ClaimNumber) Invalid();
            return evidence;
        }
        switch (proof)
        {
            case SourceOnlyRebuildProof p when p.Reason == SourceOnlyStageReason.NoConsumerProjectionManifest &&
                p.SourceManifestDigest == manifest!.SourceHash():
                if (context.Stage < RebuildStage.Deltas)
                {
                    if (p.GateToken != Guid.Empty || p.PublishedThrough != 0 || p.PendingPublicationCount != 0) Invalid();
                }
                else if (!SameGate(p.GateToken) || p.PendingPublicationCount != 0 ||
                    p.PublishedThrough != (context.Stage == RebuildStage.CatchUp ? binding.FinalHead : binding.CutoverHead) ||
                    (context.Stage == RebuildStage.CatchUp && binding.FinalHead < binding.CutoverHead)) Invalid();
                break;
            case PrepareRebuildProof p when p.ReceiptGeneration == binding.Generation && p.SourceGuardGeneration == binding.Generation:
                break;
            case ExportRebuildProof p when p.ExportId != Guid.Empty && p.CapturedSourceHead >= 0 && p.RowCount >= 0 && IsDigest(p.SnapshotDigest):
                if (sourceOnly && (p.FreezeToken == Guid.Empty || p.SourceManifestDigest != manifest!.SourceHash())) Invalid();
                if (p.SourceManifestDigest is not null && !IsDigest(p.SourceManifestDigest)) Invalid();
                break;
            case ReplayRebuildProof p:
                var export = Prior<ExportRebuildProof>();
                if (p.ExportId != export.ExportId || p.CapturedSourceHead != export.CapturedSourceHead ||
                    p.LogThrough != binding.InitialHead || p.SnapshotRowsApplied < 0 ||
                    p.SnapshotDigest != export.SnapshotDigest || p.ReceiptGeneration != binding.Generation ||
                    p.SourceGuardGeneration != binding.Generation) Invalid();
                _ = Expected(p.ExpectedProjectionEvidence, binding.InitialHead);
                break;
            case VerifyRebuildProof p:
                var reconstructed = Expected(Prior<ReplayRebuildProof>().ExpectedProjectionEvidence, binding.InitialHead);
                if (p.RowCount != reconstructed.ExpectedRowCount || p.ExpectedDigest != reconstructed.ExpectedDigest ||
                    p.ActualDigest != reconstructed.ExpectedDigest || p.VerifiedThrough != binding.InitialHead) Invalid();
                break;
            case FenceRebuildProof p when p.GateToken != Guid.Empty && p.FencedSourceHead >= Prior<ExportRebuildProof>().CapturedSourceHead && p.ActiveWriters == 0:
                break;
            case DrainRebuildProof p when SameGate(p.GateToken) && p.FencedSourceHead == Prior<FenceRebuildProof>().FencedSourceHead &&
                p.PendingOutboxCount == 0 && p.PublishedLogHead >= binding.InitialHead:
                break;
            case DeltaRebuildProof p when SameGate(p.GateToken) && p.AppliedThrough == binding.CutoverHead &&
                p.ExpectedRowCount >= 0 && p.ActualRowCount == p.ExpectedRowCount && IsDigest(p.ExpectedDigest) && p.ExpectedDigest == p.ActualDigest:
                var deltaExpected = Expected(p.ExpectedProjectionEvidence, binding.CutoverHead);
                if (p.ExpectedRowCount != deltaExpected.ExpectedRowCount || p.ExpectedDigest != deltaExpected.ExpectedDigest) Invalid();
                break;
            case PreparedCutoverRebuildProof p when SameGate(p.GateToken) && p.ComparedEpoch == binding.OldEpoch &&
                p.PreparedEpoch == binding.NewEpoch && p.PreparedThrough == binding.CutoverHead:
                _ = Prior<DeltaRebuildProof>();
                break;
            case CatchUpRebuildProof p when SameGate(p.GateToken) && p.ActiveEpoch == binding.NewEpoch &&
                binding.FinalHead >= binding.CutoverHead && p.CapturedHead == binding.FinalHead && p.AppliedThrough == p.CapturedHead && p.PendingDeliveryCount == 0:
                _ = Prior<PreparedCutoverRebuildProof>();
                break;
            case ReleaseRebuildProof p when SameGate(p.GateToken) && p.ActiveEpoch == binding.NewEpoch &&
                p.CatchUpHead == (sourceOnly ? context.PreviousProofs.OfType<SourceOnlyRebuildProof>().Single(x => x.Stage == RebuildStage.CatchUp).PublishedThrough :
                    Prior<CatchUpRebuildProof>().CapturedHead) && p.ReleasedGateCount == 1 && p.RemainingGateCount == 0:
                break;
            default: Invalid(); break;
        }
    }

    private static void Invalid() => throw new InvalidOperationException("Owner rebuild proof is missing, stale, conflicting or invalid.");
}
