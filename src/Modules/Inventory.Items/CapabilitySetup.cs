using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    internal static PartCapabilitiesV1 Capabilities(Item part)
    {
        var stock=part.ProductType==ItemProductType.Stock;
        return new(stock,stock,stock,stock&&part.ItemType==ItemType.Manufactured,
            stock?(part.ItemType==ItemType.Manufactured?new[]{"InventoryAsset","CostOfGoodsSold","SalesRevenue","WIP","MaterialAbsorption","LaborAbsorption","OverheadAbsorption"}:new[]{"InventoryAsset","CostOfGoodsSold","SalesRevenue","PurchaseAccrual"}):(part.LifecycleStatus==ItemLifecycleStatus.Runout?new[]{"SalesRevenue"}:new[]{"PurchaseExpense","SalesRevenue"}));
    }
    private static bool Supported(Item item)=>item.ItemType==ItemType.Purchased&&item.ProductType is ItemProductType.Stock or ItemProductType.NonStock or ItemProductType.Service
        ||item.ItemType==ItemType.Manufactured&&item.ProductType==ItemProductType.Stock
        ||item.ItemType==ItemType.Service&&item.ProductType==ItemProductType.Service;
    internal static bool HasStockPolicy(PolicySave policy)=>policy.IsStocked==true||policy.IsManufacturable||policy.SafetyStockQty.HasValue||policy.MinStockQty.HasValue||policy.ReorderPointQty.HasValue||policy.MaxStockQty.HasValue||policy.DefaultWarehouseId.HasValue||policy.DefaultPutawayBinId.HasValue||policy.DefaultPickBinId.HasValue||policy.DefaultReceivingBinId.HasValue||policy.DefaultShippingBinId.HasValue||policy.FixedBinId.HasValue||policy.PickStrategy!=null||policy.PutawayStrategy!=null;
    private void CapabilityIssues(Item part,List<ValidationIssue> issues,DateOnly date)
    {
        if(!Supported(part))issues.Add(new("itemType","FeatureNotAvailable","Unsupported item/product capability combination."));
        var stock=Capabilities(part).IsStocked;
        if(stock&&part.RevisionControl==RevisionControlMode.RevisionRequired)issues.Add(new("revisionControl","FeatureNotAvailable","Revision-aware stocked balance/movement capability has not been established."));
        if(!stock)
        {
            if(part.SerialTracking!=SerialTrackingLevel.None||part.LotTracking!=LotTrackingLevel.None||part.IsShelfLifeControlled)issues.Add(new("serialTracking","StockPolicyNotApplicable","Non-stock/service parts cannot enable inventory tracking or shelf-life policy."));
            if(Scoped<ItemWarehouse>().Any(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.IsActive))issues.Add(new("warehouses","StockPolicyNotApplicable","Non-stock/service parts do not own warehouse stocking policies."));
            foreach(var site in Scoped<ItemSite>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.IsActive))if(HasStockPolicy(Mappers.PartSiteMapper.Stored(site)))issues.Add(new($"sites[{site.Id}]","StockPolicyNotApplicable","Disable stocking/stock quantities and bin defaults on non-stock/service site setup."));
            if(part.RevisionControl==RevisionControlMode.RevisionRequired&&!Revisions(part.Id).Any(x=>x.Status==RevisionStatus.Released&&x.IsDefault&&x.EffectiveFrom.HasValue&&x.EffectiveFrom<=date&&(!x.EffectiveTo.HasValue||x.EffectiveTo>date)))issues.Add(new("revisionControl","ReferenceNotReady","A required non-stock/service specification revision must be released and effective; no stock revision capability is inferred."));
        }
    }
}
