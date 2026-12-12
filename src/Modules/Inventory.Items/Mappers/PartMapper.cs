using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class PartMapper
{
    internal static PartDto ToDto(Item item, ValidationResult validation,
        IReadOnlyList<ReferenceDto> evidence, PartCapabilitiesV1 capabilities) => new(
        item.Id, item.Version, item.ItemNumber, item.Name, item.ItemGroupId, item.ProductFamilyId,
        item.BaseUomId, item.PurchaseUomId, item.SalesUomId, item.ProductionUomId,
        item.ItemType.ToString(), item.ProductType.ToString(), item.SetupStatus.ToString(),
        item.LifecycleStatus.ToString(), item.SerialTracking.ToString(), item.LotTracking.ToString(),
        item.RevisionControl.ToString(), item.Description, item.SearchKeywords,
        item.IsShelfLifeControlled, item.ShelfLifeDays, item.MinimumOrderQuantity,
        item.OrderMultipleQuantity, item.ProcurementLeadTimeDays, validation, evidence,
        item.NetWeight, item.GrossWeight, item.Volume, item.CommodityCode, item.CountryOfOrigin,
        item.DangerousGoodsCode, item.LifecycleEffectiveDate is { } date ? DateOnly.FromDateTime(date) : null,
        item.LifecycleChangeReason, item.LifecycleStatusChangedAt, capabilities);
}
