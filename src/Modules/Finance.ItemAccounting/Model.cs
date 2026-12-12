using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class FinanceItemAccountingModule;
public enum PostingRole { InventoryAsset, CostOfGoodsSold, SalesRevenue, PurchaseAccrual, PurchaseExpense, InventoryAdjustmentGain, InventoryAdjustmentLoss, ScrapExpense, WIP, MaterialAbsorption, LaborAbsorption, OverheadAbsorption, SubcontractExpense, SubcontractAccrual, PurchasePriceVariance, ManufacturingVariance, RevaluationOffset, InventoryInTransit, LandedCostClearing }
public enum MappingMode { Inherit, Override, NotApplicable }
public enum AssignmentTarget { Warehouse, Part, PostingGroup, ItemGroup, ProductFamily, Company }
public sealed record RoleMapping(PostingRole Role, MappingMode Mode, Guid? AccountId = null, long RequiredAccountVersion = 0, Guid? CostCenterId = null, Guid? ProfitCenterId = null, long RequiredCostCenterVersion = 0, long RequiredProfitCenterVersion = 0);
public sealed class PostingProfile : SetupEntity
{
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public Guid FamilyId { get; set; }
 public int Revision { get; set; } = 1;
 public bool IsReleased { get; set; }
 public string MappingsJson { get; set; } = "[]";
}
public sealed class PostingGroup : SetupEntity
{
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
}
public sealed class AssignmentScopeGuard : SetupEntity { public AssignmentTarget TargetKind { get; set; } public Guid TargetId { get; set; } public Guid SiteKey { get; set; } }
public sealed class AccountingAssignment : SetupEntity
{
 public AssignmentTarget TargetKind { get; set; }
 public Guid TargetId { get; set; }
 public Guid? SiteId { get; set; }
 public Guid? ProfileId { get; set; }
 public long ProfileVersion { get; set; }
 public Guid? PostingGroupId { get; set; }
 public DateOnly EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public string OverridesJson { get; set; } = "[]";
}
public sealed class AccountProjection : ProjectionEntity
{
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public bool IsPostingAllowed { get; set; }
 public bool IsControlAccount { get; set; }
 public Guid? CurrencyId { get; set; }
 public bool RequiresCostCenter { get; set; }
 public bool RequiresProfitCenter { get; set; }
 public DateOnly? OpenedDate { get; set; }
 public DateOnly? ClosedDate { get; set; }
 public string AllowedRolesJson { get; set; } = "[]";
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class PartProjection : ProjectionEntity
{
 public string Name { get; set; } = "";
 public string ItemType { get; set; } = "";
 public string ProductType { get; set; } = "";
 public Guid? GroupId { get; set; }
 public Guid? FamilyId { get; set; }
 public bool ClassificationKnown { get; set; } = true;
 public bool IsStocked { get; set; }
 public bool IsManufactured { get; set; }
 public bool IsSubcontract { get; set; }
 public bool IsSellable { get; set; }
 public bool IsPurchasable { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class GroupProjection : ProjectionEntity { public string Name { get; set; } = ""; public Guid? ParentId { get; set; } public DateTimeOffset ObservedAt { get; set; } }
public sealed class ScopeProjection : ProjectionEntity { public string Kind { get; set; } = ""; public Guid? CurrencyId { get; set; } public Guid? ParentId { get; set; } public DateTimeOffset ObservedAt { get; set; } }
public sealed class ResolutionSnapshot : SetupEntity
{
 public Guid PartId { get; set; }
 public long PartSourceVersion { get; set; }
 public Guid? SiteId { get; set; }
 public Guid? WarehouseId { get; set; }
 public DateOnly EffectiveDate { get; set; }
 public bool IsReady { get; set; }
 public string ResultJson { get; set; } = "{}";
}
public sealed class DimensionProjection : ProjectionEntity
{
 public string Kind { get; set; } = "";
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public Guid? ParentId { get; set; }
 public DateOnly? EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class CostingProjection : ProjectionEntity
{
 public Guid PartId { get; set; }
 public long PartSourceVersion { get; set; }
 public string Method { get; set; } = "";
 public string Status { get; set; } = "";
 public Guid CurrencyId { get; set; }
 public Guid? SiteId { get; set; }
 public Guid? WarehouseId { get; set; }
 public DateOnly EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
}
public sealed class HandlerReceipt : ProjectionReceiptEntity { public Guid EventId { get; set; } public string Handler { get; set; } = ""; }
