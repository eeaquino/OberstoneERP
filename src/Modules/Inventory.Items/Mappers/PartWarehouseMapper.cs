using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class PartWarehouseMapper
{
    internal static PolicySave Stored(ItemWarehouse warehouse) => new(
        warehouse.WarehouseId, warehouse.ItemSiteId, warehouse.IsActive, warehouse.IsStocked,
        SafetyStockQty: warehouse.SafetyStockQty, MinStockQty: warehouse.MinStockQty,
        ReorderPointQty: warehouse.ReorderPointQty, MaxStockQty: warehouse.MaxStockQty,
        DefaultPutawayBinId: warehouse.DefaultPutawayBinId, DefaultPickBinId: warehouse.DefaultPickBinId,
        DefaultReceivingBinId: warehouse.DefaultReceivingBinId, DefaultShippingBinId: warehouse.DefaultShippingBinId,
        FixedBinId: warehouse.FixedBinId, PickStrategy: warehouse.PickStrategy?.ToString(),
        PutawayStrategy: warehouse.PutawayStrategy?.ToString());

    internal static PolicySave Effective(Item part, ItemSite? site, PolicySave stored) => stored with
    {
        IsPurchasable = site?.IsPurchasable ?? false,
        IsSellable = site?.IsSellable ?? false,
        IsManufacturable = site?.IsManufacturable ?? false,
        SafetyStockQty = stored.SafetyStockQty ?? site?.SafetyStockQty,
        MinStockQty = stored.MinStockQty ?? site?.MinStockQty,
        ReorderPointQty = stored.ReorderPointQty ?? site?.ReorderPointQty,
        MaxStockQty = stored.MaxStockQty ?? site?.MaxStockQty,
        LeadTimeDays = site?.LeadTimeDays ?? part.ProcurementLeadTimeDays
    };

    internal static PolicyDto ToDto(PartSetupService parts, Item part, ItemWarehouse warehouse, ItemSite? site = null)
    {
        site ??= parts.Sites(part.Id).SingleOrDefault(x => x.Id == warehouse.ItemSiteId);
        var stored = Stored(warehouse);
        var effective = Effective(part, site, stored);
        var sources = new Dictionary<string, string>
        {
            ["isStocked"] = "Warehouse (explicit override)",
            ["isPurchasable"] = "Site (not stored at Warehouse)",
            ["isSellable"] = "Site (not stored at Warehouse)",
            ["isManufacturable"] = "Site (not stored at Warehouse)",
            ["safetyStockQty"] = stored.SafetyStockQty.HasValue ? "Warehouse" : "Site",
            ["minStockQty"] = stored.MinStockQty.HasValue ? "Warehouse" : "Site",
            ["reorderPointQty"] = stored.ReorderPointQty.HasValue ? "Warehouse" : "Site",
            ["maxStockQty"] = stored.MaxStockQty.HasValue ? "Warehouse" : "Site",
            ["leadTimeDays"] = site?.LeadTimeDays.HasValue == true ? "Site" : "Part"
        };
        var evidence = new List<ReferenceDto> { parts.Reference(warehouse.WarehouseId, "Warehouse") };
        foreach (var bin in new[] { stored.DefaultPutawayBinId, stored.DefaultPickBinId, stored.DefaultReceivingBinId,
                     stored.DefaultShippingBinId, stored.FixedBinId })
            if (bin is Guid id) evidence.Add(parts.Reference(id, "Bin"));
        return new(warehouse.Id, warehouse.Version, warehouse.ItemId, "Warehouse", stored, effective, sources,
            PartWarehouseRules.Validate(parts, part, site, stored, effective), evidence);
    }

    internal static OptionDto ToOption(PolicyDto dto)
    {
        var warehouse = dto.Evidence!.First(x => x.Kind == "Warehouse");
        return new(dto.Id, warehouse.State.Status == "Unknown" ? warehouse.Id.ToString() : warehouse.Code,
            warehouse.Name, dto.Version, dto.Stored.IsActive && dto.Validation.IsReady,
            dto.Validation.IsReady ? null : "ReferenceNotReady");
    }
}
