using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class PartMapper
{
    internal static PartChangedV1 ToChangedEvent(Item item) => new()
    {
        TenantId = item.TenantId,
        CompanyId = item.CompanyId,
        Id = item.Id,
        Version = item.Version,
        PartNumber = item.ItemNumber,
        Name = item.Name,
        ItemGroupId = item.ItemGroupId,
        ProductFamilyId = item.ProductFamilyId,
        ItemType = item.ItemType.ToString(),
        ProductType = item.ProductType.ToString(),
        SetupStatus = item.SetupStatus.ToString(),
        LifecycleStatus = item.LifecycleStatus.ToString(),
        LifecycleEffectiveDate = item.LifecycleEffectiveDate is { } date ? DateOnly.FromDateTime(date) : null,
        LifecycleChangeReason = item.LifecycleChangeReason,
        BaseUomId = item.BaseUomId,
        PurchaseUomId = item.PurchaseUomId,
        SalesUomId = item.SalesUomId,
        ProductionUomId = item.ProductionUomId,
        RevisionControl = item.RevisionControl.ToString(),
        SerialTracking = item.SerialTracking.ToString(),
        LotTracking = item.LotTracking.ToString(),
        Capabilities = PartSetupService.Capabilities(item),
        IsActive = item.SetupStatus != PartSetupStatus.Archived && !item.IsDeleted
    };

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
