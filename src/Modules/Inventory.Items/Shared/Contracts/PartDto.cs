using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

public sealed record PartDto(Guid Id, long Version, string PartNumber, string Name, Guid ItemGroupId,
    Guid? ProductFamilyId, Guid BaseUomId, Guid? PurchaseUomId, Guid? SalesUomId, Guid? ProductionUomId,
    string ItemType, string ProductType, string SetupStatus, string LifecycleStatus, string SerialTracking,
    string LotTracking, string RevisionControl, string? Description, string? SearchKeywords,
    bool IsShelfLifeControlled, int? ShelfLifeDays, decimal? MinimumOrderQuantity,
    decimal? OrderMultipleQuantity, int? ProcurementLeadTimeDays, ValidationResult Validation,
    IReadOnlyList<ReferenceDto> Evidence, decimal? NetWeight, decimal? GrossWeight, decimal? Volume,
    string? CommodityCode, string? CountryOfOrigin, string? DangerousGoodsCode, DateOnly? LifecycleEffectiveDate,
    string? LifecycleChangeReason, DateTime? LifecycleStatusChangedAt, PartCapabilitiesV1 Capabilities);
