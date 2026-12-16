using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class PartSiteMapper
{
    internal static PolicySave Stored(ItemSite site) => new(
        site.SiteId, null, site.IsActive, site.IsStocked, site.IsPurchasable, site.IsSellable, site.IsManufacturable,
        site.SafetyStockQty, site.MinStockQty, site.ReorderPointQty, site.MaxStockQty, site.LeadTimeDays,
        site.DefaultWarehouseId, site.DefaultPutawayBinId, site.DefaultPickBinId);

    internal static PolicyDto ToDto(PartSetupService parts, Item part, ItemSite site)
    {
        var stored = Stored(site);
        var effective = stored with { LeadTimeDays = site.LeadTimeDays ?? part.ProcurementLeadTimeDays };
        var sources = new Dictionary<string, string> { ["leadTimeDays"] = site.LeadTimeDays.HasValue ? "Site" : "Part" };
        var evidence = new List<ReferenceDto> { parts.Reference(site.SiteId, "Site") };
        if (site.DefaultWarehouseId is Guid warehouse) evidence.Add(parts.Reference(warehouse, "Warehouse"));
        return new(site.Id, site.Version, site.ItemId, "Site", stored, effective, sources,
            PartSiteRules.Validate(parts, part, site), evidence);
    }

    internal static OptionDto ToOption(PolicyDto dto)
    {
        var site = dto.Evidence!.First(x => x.Kind == "Site");
        return new(dto.Id, site.State.Status == "Unknown" ? site.Id.ToString() : site.Code, site.Name, dto.Version,
            dto.Stored.IsActive && dto.Validation.IsReady, dto.Validation.IsReady ? null : "ReferenceNotReady");
    }
}
