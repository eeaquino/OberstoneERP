using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class PartWarehouseRules
{
    internal static ItemSite RequireWritable(PartSetupService parts, Item part, PolicySave body)
    {
        Error(!Capabilities(part).IsStocked, "StockPolicyNotApplicable", "isStocked",
            "Non-stock/service parts cannot assign warehouses or inventory stocking fields; optional site policy must be non-stock.");
        Integral(part, body);
        RequireRange(body);
        Error(body.LeadTimeDays < 0, "NonnegativeRequired", "leadTimeDays", "Lead time cannot be negative.");
        if (part.SetupStatus == PartSetupStatus.Archived) throw new ApiException(409, "Archived", "Archived parent.");
        Error(!body.IsPurchasable || !body.IsSellable || body.IsManufacturable, "OwnedBySite", "isPurchasable",
            "Purchase, sales and manufacturing flags are maintained on the part-site policy, not the warehouse.");
        Error(body.LeadTimeDays.HasValue || body.DefaultWarehouseId.HasValue, "OwnedBySite", "leadTimeDays",
            "Lead time and default warehouse are maintained on the part-site policy.");
        Error(!body.ItemSiteId.HasValue, "Required", "itemSiteId", "Part site required.");
        return parts.Sites(part.Id).SingleOrDefault(x => x.Id == body.ItemSiteId)
            ?? throw new ApiException(422, "ReferenceNotReady", "Owned part-site assignment is required.", "itemSiteId");
    }

    internal static void RequireRange(PolicySave policy) =>
        Quantities(policy.SafetyStockQty, policy.MinStockQty, policy.ReorderPointQty, policy.MaxStockQty);

    internal static void Apply(PartSetupService parts, Item part, ItemWarehouse warehouse, PolicySave body)
    {
        Error(parts.Warehouses(part.Id).Any(x => x.WarehouseId == body.ReferenceId && x.Id != warehouse.Id),
            "DuplicateAssignment", "referenceId", "Warehouse already assigned.");
        warehouse.WarehouseId = body.ReferenceId;
        warehouse.ItemSiteId = body.ItemSiteId!.Value;
        warehouse.IsActive = body.IsActive;
        warehouse.IsStocked = body.IsStocked ?? true;
        warehouse.SafetyStockQty = body.SafetyStockQty;
        warehouse.MinStockQty = body.MinStockQty;
        warehouse.ReorderPointQty = body.ReorderPointQty;
        warehouse.MaxStockQty = body.MaxStockQty;
        warehouse.DefaultPutawayBinId = body.DefaultPutawayBinId;
        warehouse.DefaultPickBinId = body.DefaultPickBinId;
        warehouse.DefaultReceivingBinId = body.DefaultReceivingBinId;
        warehouse.DefaultShippingBinId = body.DefaultShippingBinId;
        warehouse.FixedBinId = body.FixedBinId;
        warehouse.PickStrategy = body.PickStrategy == null ? null : EnumValue<PickStrategy>(body.PickStrategy, "pickStrategy");
        warehouse.PutawayStrategy = body.PutawayStrategy == null ? null : EnumValue<PutawayStrategy>(body.PutawayStrategy, "putawayStrategy");
    }

    internal static ValidationResult Validate(PartSetupService parts, Item part, ItemWarehouse warehouse)
    {
        var site = parts.Sites(part.Id).SingleOrDefault(x => x.Id == warehouse.ItemSiteId);
        var stored = PartWarehouseMapper.Stored(warehouse);
        return Validate(parts, part, site, stored, PartWarehouseMapper.Effective(part, site, stored));
    }

    internal static ValidationResult Validate(PartSetupService parts, Item part, ItemSite? site, PolicySave stored, PolicySave effective)
    {
        var issues = new List<ValidationIssue>();
        Capture(issues, () => RequireRange(stored));
        if (site == null || !site.IsActive)
            issues.Add(new("itemSiteId", "ReferenceNotReady", "Active part site required."));
        else
        {
            parts.Ref(issues, site.SiteId, "Site", "itemSiteId", part.CompanyId);
            parts.Ref(issues, stored.ReferenceId, "Warehouse", "warehouseId", site.SiteId);
            Capture(issues, () => RequireRange(effective));
        }
        Capture(issues, () => Integral(part, stored));
        parts.Bin(issues, stored.DefaultPutawayBinId, "defaultPutawayBinId", stored.ReferenceId, "Putaway");
        parts.Bin(issues, stored.DefaultPickBinId, "defaultPickBinId", stored.ReferenceId, "Pick");
        parts.Bin(issues, stored.DefaultReceivingBinId, "defaultReceivingBinId", stored.ReferenceId, "Receiving");
        parts.Bin(issues, stored.DefaultShippingBinId, "defaultShippingBinId", stored.ReferenceId, "Shipping");
        parts.Bin(issues, stored.FixedBinId, "fixedBinId", stored.ReferenceId, "Storage");
        return new(issues.Count == 0, issues);
    }
}
