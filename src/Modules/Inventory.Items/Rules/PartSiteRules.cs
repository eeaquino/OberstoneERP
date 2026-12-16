using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class PartSiteRules
{
    internal static void RequireWritable(Item part, PolicySave body)
    {
        Error(!Capabilities(part).IsStocked && HasStockPolicy(body), "StockPolicyNotApplicable", "isStocked",
            "Non-stock/service parts cannot assign warehouses or inventory stocking fields; optional site policy must be non-stock.");
        Integral(part, body);
        Quantities(body.SafetyStockQty, body.MinStockQty, body.ReorderPointQty, body.MaxStockQty);
        Error(body.LeadTimeDays < 0, "NonnegativeRequired", "leadTimeDays", "Lead time cannot be negative.");
        if (part.SetupStatus == PartSetupStatus.Archived) throw new ApiException(409, "Archived", "Archived parent.");
        Error(body.ItemSiteId.HasValue || body.DefaultReceivingBinId.HasValue || body.DefaultShippingBinId.HasValue ||
              body.FixedBinId.HasValue || body.PickStrategy != null || body.PutawayStrategy != null,
            "WarehousePolicyOnly", "itemSiteId", "Warehouse-only policy fields cannot be saved on a site.");
    }

    internal static void Apply(PartSetupService parts, Item part, ItemSite site, PolicySave body)
    {
        Error(parts.Sites(part.Id).Any(x => x.SiteId == body.ReferenceId && x.Id != site.Id),
            "DuplicateAssignment", "referenceId", "Site already assigned.");
        site.SiteId = body.ReferenceId;
        site.IsActive = body.IsActive;
        site.IsStocked = body.IsStocked ?? Capabilities(part).IsStocked;
        site.IsPurchasable = body.IsPurchasable;
        site.IsSellable = body.IsSellable;
        site.IsManufacturable = body.IsManufacturable;
        site.SafetyStockQty = body.SafetyStockQty;
        site.MinStockQty = body.MinStockQty;
        site.ReorderPointQty = body.ReorderPointQty;
        site.MaxStockQty = body.MaxStockQty;
        site.LeadTimeDays = body.LeadTimeDays;
        site.DefaultWarehouseId = body.DefaultWarehouseId;
        site.DefaultPutawayBinId = body.DefaultPutawayBinId;
        site.DefaultPickBinId = body.DefaultPickBinId;
    }

    internal static ValidationResult Validate(PartSetupService parts, Item part, ItemSite site)
    {
        var issues = new List<ValidationIssue>();
        var stored = PartSiteMapper.Stored(site);
        if (!Capabilities(part).IsStocked && HasStockPolicy(stored))
            issues.Add(new("isStocked", "StockPolicyNotApplicable", "Non-stock/service site policy cannot contain inventory stocking fields."));
        Capture(issues, () => Quantities(site.SafetyStockQty, site.MinStockQty, site.ReorderPointQty, site.MaxStockQty));
        Capture(issues, () => Integral(part, stored));
        parts.Ref(issues, site.SiteId, "Site", "siteId", part.CompanyId);
        if (site.DefaultWarehouseId is Guid warehouse)
            parts.Ref(issues, warehouse, "Warehouse", "defaultWarehouseId", site.SiteId);
        CheckBin(site.DefaultPutawayBinId, "defaultPutawayBinId", "Putaway");
        CheckBin(site.DefaultPickBinId, "defaultPickBinId", "Pick");
        if (site.IsManufacturable && part.ItemType != ItemType.Manufactured)
            issues.Add(new("isManufacturable", "IncompatibleClassification", "Manufacturable site enablement requires a manufactured part."));
        return new(issues.Count == 0, issues);

        void CheckBin(Guid? id, string field, string use)
        {
            if (!id.HasValue) return;
            if (site.DefaultWarehouseId is Guid parent) parts.Bin(issues, id, field, parent, use);
            else issues.Add(new("defaultWarehouseId", "Required", "Warehouse required to validate site bins."));
        }
    }
}
