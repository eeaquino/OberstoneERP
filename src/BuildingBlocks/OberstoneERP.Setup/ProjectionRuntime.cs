namespace OberstoneERP.Setup;

public static class ProjectionGenerations
{
    // Explicit old-row backfill value; NEVER Guid.Empty and never a random per-process default.
    public static readonly Guid Legacy = Guid.Parse("00000000-0000-0000-0000-000000000001");
}

/// <summary>Only local reference projections inherit this type. Ordinary business keys do not change.</summary>
public abstract class ProjectionEntity : SetupEntity
{
    public Guid GenerationId { get; set; } = ProjectionGenerations.Legacy;
}
public abstract class ProjectionReceiptEntity : ProjectionEntity { }

public enum ProjectionExecutionKind { CurrentEvent, StandbyReplay, FrozenExport, DerivedExportReconciliation }
public enum ProjectionImportKind { AuthoritativeFrozen, DerivedReconciliation }

/// <summary>Installed only by infrastructure after validating the actual sealed export and consumer claim.
/// Owners may inspect it, but cannot install it or turn live version guards into force-update flags.</summary>
public sealed record ProjectionImportProvenance(Guid ExportId, string SourceOwner, long FactOrdinal,
    Guid FactEventId, string ContractName, string CanonicalPayloadHash, ProjectionImportKind Kind);

public sealed record ProjectionExecutionScope(string Owner, Guid TenantId, Guid CompanyId,
    Guid GenerationId, ProjectionExecutionKind Kind, Guid OperationId, long ClaimNumber,
    bool AllCompanies = false, ProjectionImportProvenance? Import = null)
{
    public bool IsStandby => Kind == ProjectionExecutionKind.StandbyReplay;
    public bool FixedGeneration => Kind is ProjectionExecutionKind.StandbyReplay or ProjectionExecutionKind.DerivedExportReconciliation;
    public bool ReadOnly => Kind is ProjectionExecutionKind.FrozenExport or ProjectionExecutionKind.DerivedExportReconciliation;
}

public sealed record ProjectionOwnerVerification(long AppliedThrough, long RowCount, string Digest);
public interface IProjectionGenerationVerifier
{
    string Owner { get; }
    Task<ProjectionOwnerVerification> VerifyAsync(Guid tenantId, Guid generationId, CancellationToken ct);
}

/// <summary>Owner-facing runtime boundary; implementation remains infrastructure-owned.</summary>
public interface IProjectionEpochRuntime : IProjectionExecutionContext
{
    Task<Guid> CurrentGenerationAsync(Guid tenantId, CancellationToken ct = default);
    Task PrepareStandbyAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct = default);
    Task<IDisposable> EnterStandbyAsync(Guid operationId, string owner, Guid companyId, long claimNumber, CancellationToken ct = default);
    Task<IDisposable> EnterDerivedExportAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct = default);
    Task<Guid> FenceAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct = default);
    Task MarkPreparedAsync(Guid operationId, string owner, long claimNumber, Guid gateToken, long requiredHead, string expectedDigest, CancellationToken ct = default);
    Task ReleaseAsync(Guid operationId, string owner, long claimNumber, Guid gateToken, CancellationToken ct = default);
}

/// <summary>Trusted server scope, not a client header, request DTO or mutable owner service.</summary>
public interface IProjectionExecutionContext
{
    ProjectionExecutionScope? Current { get; }
}

public sealed record ProjectionHandlerRegistration(Type HandlerType, Type EventType, string Owner,
    RebuildHandlerRole Role);
public interface IProjectionHandlerRegistry
{
    ProjectionHandlerRegistration? Find(Type handlerType, Type eventType);
}

/// <summary>Closed registration. No namespace heuristics or arbitrary Type.GetType discovery.</summary>
public sealed class ProjectionHandlerRegistry : IProjectionHandlerRegistry
{
    private readonly IReadOnlyDictionary<(Type, Type), ProjectionHandlerRegistration> registrations;
    public ProjectionHandlerRegistry(IEnumerable<ProjectionHandlerRegistration> registrations)
    {
        var entries = registrations.ToArray();
        if (entries.Any(x => string.IsNullOrWhiteSpace(x.Owner) || !Enum.IsDefined(x.Role) ||
            x.HandlerType.ContainsGenericParameters || x.EventType.ContainsGenericParameters) ||
            entries.DistinctBy(x => (x.HandlerType, x.EventType)).Count() != entries.Length)
            throw new InvalidOperationException("Projection handler registrations must be closed and unique.");
        this.registrations = entries.ToDictionary(x => (x.HandlerType, x.EventType));
    }
    public ProjectionHandlerRegistration? Find(Type handlerType, Type eventType) =>
        registrations.GetValueOrDefault((handlerType, eventType));
}

public sealed record ProjectionParticipant(string Owner, string ManifestHash, int ProjectionHandlerCount,
    bool SourceOnly = false)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Owner) || Owner.Length > 120 || !RebuildProofs.IsDigest(ManifestHash) ||
            ProjectionHandlerCount < 0 || SourceOnly != (ProjectionHandlerCount == 0))
            throw new InvalidOperationException("Source-only participation is explicit; projection handlers are never invented.");
    }
}
