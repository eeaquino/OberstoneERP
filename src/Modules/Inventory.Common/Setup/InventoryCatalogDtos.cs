using OberstoneERP.Modules.Inventory.Common.Entities;
namespace OberstoneERP.Modules.Inventory.Common.Setup;
public sealed class InventoryQuery
{
    public Guid Id {get;set;}
    public Guid[] Ids {get;set;}=[];
    public string? Search {get;set;}
    public int Page {get;set;}=1;
    public int PageSize {get;set;}=25;
    public bool IncludeInactive {get;set;}
    public Guid? SiteId {get;set;}
    public Guid? WarehouseId {get;set;}
    public Guid? StorageLocationId {get;set;}
    public Guid? BaseUomId {get;set;}
    public Guid? TargetUomId {get;set;}
    public Guid? ItemId {get;set;}
    public UomClass? UomClass {get;set;}
    public StorageBinType? BinType {get;set;}
}
public sealed class InventoryWrite
{
    public Guid Id {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public bool IsActive {get;set;}=true;
    public Guid SiteId {get;set;}
    public Guid WarehouseId {get;set;}
    public Guid StorageLocationId {get;set;}
    public Guid BaseUomId {get;set;}
    public Guid TargetUomId {get;set;}
    public Guid? ItemId {get;set;}
    public decimal ConversionFactor {get;set;}=1;
    public UomClass UomClass {get;set;}
    public int DecimalPlaces {get;set;}=2;
    public string? Symbol {get;set;}
    public WarehouseType WarehouseType {get;set;}
    public StorageBinType BinType {get;set;}
    public decimal? MaxWeightCapacity {get;set;}
    public decimal? MaxVolumeCapacity {get;set;}
    public decimal? MaxItemQuantity {get;set;}
    public int? MaxSkuCount {get;set;}
}
public sealed class InventoryDto
{
    public Guid Id {get;set;}
    public string Kind {get;set;}="";
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public Guid CompanyId {get;set;}
    public bool IsActive {get;set;}
    public bool IsDeleted {get;set;}
    public bool IsEligible {get;set;}
    public long Version {get;set;}
    public Guid? SiteId {get;set;}
    public Guid? WarehouseId {get;set;}
    public Guid? StorageLocationId {get;set;}
    public Guid? BaseUomId {get;set;}
    public Guid? TargetUomId {get;set;}
    public Guid? ItemId {get;set;}
    public decimal? ConversionFactor {get;set;}
    public int? UomClass {get;set;}
    public int? DecimalPlaces {get;set;}
    public string? Symbol {get;set;}
    public int? WarehouseType {get;set;}
    public int? BinType {get;set;}
    public decimal? MaxWeightCapacity {get;set;}
    public decimal? MaxVolumeCapacity {get;set;}
    public decimal? MaxItemQuantity {get;set;}
    public int? MaxSkuCount {get;set;}
    public long? ScopeSourceVersion {get;set;}
    public DateTimeOffset? ScopeObservedAt {get;set;}
    public string EligibilityReason => IsEligible?"Eligible":"InactiveOrReferenceNotReady";
}
