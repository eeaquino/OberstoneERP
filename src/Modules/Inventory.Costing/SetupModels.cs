using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing;
public sealed class InventoryCostingModule;
public sealed class PartCostingPolicy : SetupEntity
{
 public Guid PartId { get; set; }
 public Guid? SiteId { get; set; }
 public Guid? WarehouseId { get; set; }
 public string Mode { get; set; } = "Override";
 public string CostingMethod { get; set; } = "StandardCosting";
 public Guid CurrencyId { get; set; }
 public DateOnly EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public string Status { get; set; } = "Draft";
 public long PartSourceVersion { get; set; }
 public Guid? ApprovedBy { get; set; }
 public DateTimeOffset? ApprovedAt { get; set; }
 public long ReadinessVersion { get; set; }
}
public sealed class CostingPartReference : ProjectionEntity
{
 public long ArbitrationVersion { get; set; }
 public long CostingIdentityVersion { get; set; }
 public string ProductType { get; set; } = "";
 public string SerialTracking { get; set; } = "";
 public string LotTracking { get; set; } = "";
 public string RevisionControl { get; set; } = "";
 public string Number { get; set; } = "";
 public string Name { get; set; } = "";
 public string ItemType { get; set; } = "";
 public string SetupStatus { get; set; } = "";
 public string LifecycleStatus { get; set; } = "";
 public Guid BaseUomId { get; set; }
 public DateTimeOffset SourceTimestamp { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class CostingCatalogReference : ProjectionEntity
{
 public string Kind { get; set; } = "";
 public Guid? ParentId { get; set; }
 public Guid? CurrencyId { get; set; }
 public DateTimeOffset SourceTimestamp { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class CostingRateReference : ProjectionEntity
{
 public string Kind { get; set; } = "ManufacturingCostRate";
 public string TargetKind { get; set; } = "";
 public Guid TargetId { get; set; }
 public string RateKind { get; set; } = "";
 public Guid CurrencyId { get; set; }
 public decimal AmountPerHour { get; set; }
 public DateOnly EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public string Status { get; set; } = "Draft";
 public DateTimeOffset SourceTimestamp { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class CostingReceipt : ProjectionReceiptEntity { public Guid EventId { get; set; } public string Handler { get; set; } = ""; }
// Parent adapters relay immutable released manufacturing snapshots; rates are nullable, never fabricated.
public sealed class ReleasedCostInput : ProjectionEntity
{
 public long ReleaseVersion { get; set; }
 public long EligibilityVersion { get; set; }
 public DateTimeOffset ReleaseTimestamp { get; set; }
 public DateTimeOffset EligibilityTimestamp { get; set; }
 public Guid PartId { get; set; }
 public Guid? SiteId { get; set; }
 public Guid CurrencyId { get; set; }
 public Guid BaseUomId { get; set; }
 public DateOnly EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public string ComponentsJson { get; set; } = "[]";
 public string Kind { get; set; } = "";
 public string SnapshotJson { get; set; } = "";
 public string? RoutingSnapshotJson { get; set; }
 public long PartSourceVersion { get; set; }
 public Guid? BomVersionId { get; set; }
 public long BomSourceVersion { get; set; }
 public Guid? RoutingVersionId { get; set; }
 public long RoutingSourceVersion { get; set; }
 public Guid OutputUomId { get; set; }
 public decimal OutputBaseQuantity { get; set; }
 public decimal OutputToPartBaseFactor { get; set; }
 public long OutputUomSourceVersion { get; set; }
 public long OutputUomRequiredVersion { get; set; }
 public decimal MinimumQuantity { get; set; }
 public decimal? MaximumQuantity { get; set; }
 public DateTimeOffset SourceTimestamp { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed record PolicySave(Guid PartId, Guid? SiteId, Guid? WarehouseId, string Mode, string CostingMethod, Guid CurrencyId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, long PartSourceVersion);
public sealed record CostSave(Guid PartId, Guid PolicyId, long PolicyVersion, long PartSourceVersion, string VersionCode, Guid CurrencyId, Guid BaseUomId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, decimal MaterialCost, decimal LaborCost, decimal OverheadCost, decimal SubcontractCost, decimal FreightCost, decimal OtherCost, string VersionType = "Current", string? Description = null);
public sealed class CostingList { public Guid? PartId { get; set; } public string? Search { get; set; } public string? Ids { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public bool IncludeInactive { get; set; } }
public sealed class CostingId { public Guid Id { get; set; } }
public sealed record PolicyDto(Guid Id,long Version,PolicySave Values,string Status,bool IsActive,ValidationResult Validation,ReferenceState PartReference);
public sealed record CostDto(Guid Id,long Version,CostSave Values,string Status,bool IsActive,decimal TotalCost,ValidationResult Validation,ReferenceState PartReference);
public sealed record ResolveRequest(Guid PartId,Guid? SiteId,Guid? WarehouseId,DateOnly EffectiveDate);
public sealed record EffectivePolicy(PolicyDto? Policy,IReadOnlyList<Guid> InheritanceChain,ValidationResult Validation,ReferenceState PartReference);
public sealed record EffectiveCostDto(CostDto? Cost,EffectivePolicy Policy,ValidationResult Validation);
public sealed record EstimateComponent(string Bucket,Guid? PartId,decimal Quantity,decimal? UnitRate,Guid CurrencyId,long SourceVersion,Guid? RateId=null,DateTimeOffset? ObservedAt=null,Guid? OperationId=null,string? RateKind=null,string? RateTargetKind=null,Guid? RateTargetId=null,RoutingSubcontractQuoteV1? SubcontractQuote=null,ReferenceState? CompanyReference=null);
public sealed record EstimateRequest(Guid PartId,Guid? SiteId,Guid? WarehouseId,DateOnly EffectiveDate,decimal Quantity,Guid CurrencyId,Guid? ReleasedInputId = null,IReadOnlyList<EstimateComponent>? Components = null);
public sealed record EstimateLine(string Bucket,Guid? PartId,decimal Quantity,decimal? UnitRate,decimal? Value,long SourceVersion,Guid? RateId=null,DateTimeOffset? ObservedAt=null,Guid? OperationId=null,string? RateKind=null,string? RateTargetKind=null,Guid? RateTargetId=null,RoutingSubcontractQuoteV1? SubcontractQuote=null,ReferenceState? CompanyReference=null);
public sealed record CostOutputEvidence(Guid PartId,long PartSourceVersion,Guid UomId,decimal BaseQuantity,decimal ToPartBaseFactor,long RequiredUomVersion,long ObservedUomVersion,DateTimeOffset? UomObservedAt);
public sealed record EstimateDto(Guid CurrencyId,decimal? Total,IReadOnlyList<EstimateLine> Components,ValidationResult Validation,EffectivePolicy Policy,ReferenceState? ManufacturingReference,CostOutputEvidence? OutputEvidence=null)
{
 public string EvidenceSource => ManufacturingReference==null?"ExplicitUnsavedInputs":"FrozenReleasedDefinition";
 public string EstimateBasis => "Nominal";
 public bool IsSchedulingEstimate => false;
}
