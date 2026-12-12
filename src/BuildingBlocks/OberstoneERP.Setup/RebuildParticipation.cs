using System.Text.Json;

namespace OberstoneERP.Setup;

public enum RebuildParticipantKind { SourceAndConsumer, SourceOnly, ConsumerOnly }

/// <summary>Explicit publisher whitelist; names are validated, never dynamically resolved.</summary>
public sealed record RebuildSourceType(string EventType, string AssemblyName, string SerializationTypeName);

/// <summary>Reconstructed from the frozen dataset and bounded log BEFORE applying/verifying projection rows.
/// The infrastructure supplies this evidence, not an operator flag or the observed projection digest.</summary>
public sealed record ExpectedProjectionEvidence(RebuildBinding Binding, Guid DatasetId,
    string SourceManifestDigest, long Watermark, string ProjectionManifestDigest,
    long ExpectedRowCount, string ExpectedDigest)
{
    public string Identity => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(this,
        new JsonSerializerOptions { IgnoreReadOnlyProperties = true }));
}

public enum SourceOnlyStageReason { NoConsumerProjectionManifest }

/// <summary>Authenticated role applicability, not a zero-row projection receipt. Export, fence, drain
/// and release still require their genuine typed proofs. Publication evidence is mandatory after drain.</summary>
public sealed record SourceOnlyRebuildProof(RebuildBinding Binding, RebuildStage ApplicableStage,
    string SourceManifestDigest, SourceOnlyStageReason Reason, Guid GateToken = default,
    long PublishedThrough = 0, long PendingPublicationCount = 0)
    : RebuildProof(Binding, ApplicableStage);

/// <summary>Owner standby epoch is PREPARED only. This proof never publishes tenant visibility.</summary>
public sealed record PreparedCutoverRebuildProof(RebuildBinding Binding, Guid GateToken,
    Guid ComparedEpoch, Guid PreparedEpoch, long PreparedThrough)
    : RebuildProof(Binding, RebuildStage.Cutover);

/// <summary>Required root infrastructure responsibilities, not owner-advertised capabilities.
/// The legacy operator deliberately has no implementation: actual epoch runtime must bridge all three.</summary>
public enum RebuildInfrastructureRequirement
{
    FenceAllSourcesBeforeDrainAndCapture,
    PublishSingleTenantVisibilityAfterAllPrepared,
    FixFinalHeadAndCatchUpAllBeforeGateRelease,
    IndependentlyReconstructExpectedProjection
}

public static class RebuildInfrastructureBridge
{
    public static IReadOnlyList<RebuildInfrastructureRequirement> Required { get; } =
        Array.AsReadOnly(Enum.GetValues<RebuildInfrastructureRequirement>());
    public const string MissingReason = "RequiredInfrastructureBridgeNotWired";
}
