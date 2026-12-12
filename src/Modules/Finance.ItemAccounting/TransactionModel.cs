using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class AdjustmentTypeProjection : ProjectionEntity
{
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public string Direction { get; set; } = "";
 public bool RequiresApproval { get; set; }
 public bool RequiresReason { get; set; }
 public bool AllowManualAdjustment { get; set; }
 public bool AllowPhysicalInventory { get; set; }
 public bool AllowCycleCount { get; set; }
 public bool AllowsPositive { get; set; }
 public bool AllowsNegative { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class AdjustmentPostingPolicy : SetupEntity
{
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public Guid FamilyId { get; set; }
 public int Revision { get; set; } = 1;
 public Guid AdjustmentTypeId { get; set; }
 public long RequiredTypeVersion { get; set; }
 public Guid? CurrencyId { get; set; }
 public long RequiredCurrencyVersion { get; set; }
 public Guid? SiteId { get; set; }
 public DateOnly EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public bool IsReleased { get; set; }
 public string MappingsJson { get; set; } = "[]";
}
public sealed record TransactionPreviewResult(bool IsReady, string TransactionKind, AccountingResolution? Resolution, AccountingResolution? SourceResolution, AccountingResolution? DestinationResolution, RoleResolution? AdjustmentOffset, RoleResolution? TransitAccount, IReadOnlyList<PreviewLine> Lines, IReadOnlyList<ValidationIssue> Issues);
