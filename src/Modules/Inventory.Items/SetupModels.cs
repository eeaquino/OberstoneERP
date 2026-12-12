using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed class InventoryItemsModule { }
public sealed class ProductFamily : SetupEntity { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public string? Description { get; set; } }
public sealed class ItemReference : ProjectionEntity
{
    public string Kind { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public long SourceVersion { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public Guid? ParentId { get; set; }
    public Guid? CurrencyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? FromUomId { get; set; }
    public Guid? ToUomId { get; set; }
    public Guid? PartId { get; set; }
    public Guid? RevisionId { get; set; }
    public long RevisionSourceVersion { get; set; }
    public decimal? Factor { get; set; }
    public bool IsReady { get; set; }
    public long PartSourceVersion { get; set; }
    public long PartTypeSourceVersion { get; set; }
    public long CompanySourceVersion { get; set; }
    public long CurrencySourceVersion { get; set; }
    public string RequiredRolesJson { get; set; } = "[]";
    public string? Detail { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int? UomClass { get; set; }
    public int? DecimalPlaces { get; set; }
    public int? BinType { get; set; }
    public decimal? MaxItemQuantity { get; set; }
}
public sealed class RevisionTransition : SetupEntity
{
    public Guid RevisionId { get; set; }
    public string FromStatus { get; set; } = "";
    public string ToStatus { get; set; } = "";
    public string? Reason { get; set; }
}
public sealed record PartSave(string PartNumber, string Name, Guid ItemGroupId, Guid BaseUomId,
    Guid? ProductFamilyId = null, string? Description = null, string? SearchKeywords = null,
    string ItemType = "Purchased", string ProductType = "Stock", Guid? PurchaseUomId = null,
    Guid? SalesUomId = null, Guid? ProductionUomId = null, string SerialTracking = "None",
    string LotTracking = "None", string RevisionControl = "None", bool IsShelfLifeControlled = false,
    int? ShelfLifeDays = null, decimal? MinimumOrderQuantity = null, decimal? OrderMultipleQuantity = null,
    int? ProcurementLeadTimeDays = null, decimal? NetWeight = null, decimal? GrossWeight = null,
    decimal? Volume = null, string? CommodityCode = null, string? CountryOfOrigin = null, string? DangerousGoodsCode = null);
public sealed record PartDto(Guid Id, long Version, string PartNumber, string Name, Guid ItemGroupId,
    Guid? ProductFamilyId, Guid BaseUomId, Guid? PurchaseUomId, Guid? SalesUomId, Guid? ProductionUomId,
    string ItemType, string ProductType, string SetupStatus, string LifecycleStatus, string SerialTracking,
    string LotTracking, string RevisionControl, string? Description, string? SearchKeywords,
    bool IsShelfLifeControlled, int? ShelfLifeDays, decimal? MinimumOrderQuantity,
    decimal? OrderMultipleQuantity, int? ProcurementLeadTimeDays, ValidationResult Validation, IReadOnlyList<ReferenceDto> Evidence, decimal? NetWeight, decimal? GrossWeight, decimal? Volume, string? CommodityCode, string? CountryOfOrigin, string? DangerousGoodsCode, DateOnly? LifecycleEffectiveDate, string? LifecycleChangeReason, DateTime? LifecycleStatusChangedAt, OberstoneERP.Modules.Inventory.Items.Contracts.PartCapabilitiesV1 Capabilities);
public sealed record OptionDto(Guid Id, string Code, string Name, long Version, bool IsSelectable, string? Reason);
public sealed record CatalogSave(string Code, string Name, string? Description = null, Guid? ParentId = null, bool IsActive = true);
public sealed record CatalogDto(Guid Id, long Version, string Code, string Name, string? Description, Guid? ParentId, bool IsActive);
public sealed record RevisionSave(string RevisionCode, string? Specification = null, DateOnly? EffectiveFrom = null, DateOnly? EffectiveTo = null, bool IsDefault = true, string? Notes = null);
public sealed record RevisionDto(Guid Id, Guid PartId, long Version, string RevisionCode, string? Specification, string Status, DateOnly? EffectiveFrom, DateOnly? EffectiveTo, bool IsDefault, Guid? ClonedFromRevisionId, Guid? ApprovedBy, DateTime? ApprovedAt, DateTimeOffset? ReleasedAt, string? Notes);
public sealed record PolicySave(Guid ReferenceId, Guid? ItemSiteId = null, bool IsActive = true, bool? IsStocked = null,
    bool IsPurchasable = true, bool IsSellable = true, bool IsManufacturable = false,
    decimal? SafetyStockQty = null, decimal? MinStockQty = null, decimal? ReorderPointQty = null,
    decimal? MaxStockQty = null, int? LeadTimeDays = null, Guid? DefaultWarehouseId = null,
    Guid? DefaultPutawayBinId = null, Guid? DefaultPickBinId = null, Guid? DefaultReceivingBinId = null,
    Guid? DefaultShippingBinId = null, Guid? FixedBinId = null, string? PickStrategy = null, string? PutawayStrategy = null);
public sealed record PolicyDto(Guid Id, long Version, Guid PartId, string Kind, PolicySave Stored, PolicySave Effective, IReadOnlyDictionary<string,string> Sources, ValidationResult Validation, IReadOnlyList<ReferenceDto>? Evidence = null);
public sealed record BarcodeSave(string Barcode, string BarcodeType = "Code128", decimal? Quantity = null, Guid? UomId = null, bool IsPrimary = false, bool IsActive = true, string? Description = null);
public sealed record BarcodeDto(Guid Id, long Version, Guid PartId, BarcodeSave Value, ValidationResult Validation, IReadOnlyList<ReferenceDto> Evidence);
public sealed record AlternativeSave(Guid AlternativeItemId, string Type = "Substitute", int Priority = 1, decimal? ConversionFactor = null, DateOnly? EffectiveFrom = null, DateOnly? EffectiveTo = null, string? Notes = null, bool IsActive = true);
public sealed record AlternativeDto(Guid Id, long Version, Guid PartId, AlternativeSave Value, ValidationResult Validation);
public sealed record ActionSave(string? Reason = null, string? Code = null, string? LifecycleStatus = null, DateOnly? EffectiveDate = null);
public sealed class ListRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public string? Search { get; set; } public bool IncludeInactive { get; set; } public string? Ids { get; set; } public DateOnly? Date { get; set; } public Guid? PartId { get; set; } public string? Kind { get; set; } }
