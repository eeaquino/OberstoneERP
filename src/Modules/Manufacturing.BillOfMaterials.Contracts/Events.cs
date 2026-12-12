using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
public sealed record BomSourceVersionV1(string Kind, Guid Id, long Version);
public abstract record BomVersionEventV1 : IIntegrationEvent
{
 public Guid EventId { get; init; } = Guid.CreateVersion7();
 public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
 public required Guid TenantId { get; init; }
 public required Guid CompanyId { get; init; }
 public required Guid Id { get; init; }
 public required long Version { get; init; }
 public required Guid BomFamilyId { get; init; }
 public required Guid PartId { get; init; }
 public Guid? PartRevisionId { get; init; }
 public Guid? SiteId { get; init; }
 public required string VersionLabel { get; init; }
 public DateOnly EffectiveFrom { get; init; }
 public DateOnly? EffectiveTo { get; init; }
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
[EventName("Erp.Manufacturing.BillOfMaterials.BomVersionReleased.v1")]
public sealed record BomVersionReleasedV1 : BomVersionEventV1
{
 public required string SnapshotJson { get; init; }
 public required IReadOnlyList<BomSourceVersionV1> SourceVersions { get; init; }
}
[EventName("Erp.Manufacturing.BillOfMaterials.BomVersionChanged.v1")]
public sealed record BomVersionChangedV1 : BomVersionEventV1
{
 public required string Status { get; init; }
 public bool IsActive { get; init; }
}
// Immutable executable document; allocation to routing-operation IDs belongs to Engineering.
public sealed record BomSnapshotV1(Guid Id, Guid BomFamilyId, Guid PartId, Guid? PartRevisionId, Guid? SiteId,
 string Code, string VersionLabel, DateOnly EffectiveFrom, DateOnly? EffectiveTo, decimal BaseQuantity,
 Guid BaseUomId, decimal YieldPercentage, string BomType, IReadOnlyList<BomComponentSnapshotV1> Components);
public sealed record BomComponentSnapshotV1(Guid Id, int LineNumber, Guid PartId, Guid? RevisionId,
 string RevisionPolicy, Guid UomId, decimal Quantity, decimal ScrapPercentage, decimal FixedScrapQuantity,
 bool IsFixedQuantity, bool IsBackflush, string ComponentType, Guid? SubAssemblyBomVersionId,
 IReadOnlyList<BomAlternateSnapshotV1> Alternatives)
{
 // Frozen conversion from this component UOM into the pinned child BOM output UOM.
 public decimal SubAssemblyUomFactor { get; init; } = 1m;
 public string? Comment { get; init; }
 public string? ReferenceDesignator { get; init; }
}
public sealed record BomAlternateSnapshotV1(Guid Id, Guid PartId, Guid? RevisionId, Guid UomId, int Priority,
 decimal ConversionFactor, decimal MaxSubstitutionPercentage, bool IsAutoSubstitute,
 DateOnly EffectiveFrom, DateOnly? EffectiveTo);
