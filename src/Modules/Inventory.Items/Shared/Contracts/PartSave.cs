namespace OberstoneERP.Modules.Inventory.Items;

public sealed record PartSave(string PartNumber, string Name, Guid ItemGroupId, Guid BaseUomId,
    Guid? ProductFamilyId = null, string? Description = null, string? SearchKeywords = null,
    string ItemType = "Purchased", string ProductType = "Stock", Guid? PurchaseUomId = null,
    Guid? SalesUomId = null, Guid? ProductionUomId = null, string SerialTracking = "None",
    string LotTracking = "None", string RevisionControl = "None", bool IsShelfLifeControlled = false,
    int? ShelfLifeDays = null, decimal? MinimumOrderQuantity = null, decimal? OrderMultipleQuantity = null,
    int? ProcurementLeadTimeDays = null, decimal? NetWeight = null, decimal? GrossWeight = null,
    decimal? Volume = null, string? CommodityCode = null, string? CountryOfOrigin = null, string? DangerousGoodsCode = null);
