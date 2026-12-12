using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    private static void Quantities(decimal? safety,decimal? min,decimal? reorder,decimal? max)
    {
        Precision(safety,"safetyStockQty",4,100000000000000m);Precision(min,"minStockQty",4,100000000000000m);Precision(reorder,"reorderPointQty",4,100000000000000m);Precision(max,"maxStockQty",4,100000000000000m);
        Error(safety<0,"NonnegativeRequired","safetyStockQty","Must be nonnegative.");Error(min<0,"NonnegativeRequired","minStockQty","Must be nonnegative.");Error(reorder<0,"NonnegativeRequired","reorderPointQty","Must be nonnegative.");Error(max<0,"NonnegativeRequired","maxStockQty","Must be nonnegative.");Error(min>reorder||min>max||reorder>max,"InvalidStockRange","reorderPointQty","Require min <= reorder <= max where provided.");
    }
    private static void Integral(Item part,PolicySave body)
    {
        if(part.SerialTracking==SerialTrackingLevel.None)return;
        foreach(var field in new[]{("safetyStockQty",body.SafetyStockQty),("minStockQty",body.MinStockQty),("reorderPointQty",body.ReorderPointQty),("maxStockQty",body.MaxStockQty)})Error(field.Item2.HasValue&&decimal.Truncate(field.Item2.Value)!=field.Item2,"IntegralRequired",field.Item1,"Serial quantities must be integral.");
    }
    private ValidationResult ValidateSite(ItemSite site)
    {
        var issues=new List<ValidationIssue>();if(!Capabilities(Part(site.ItemId)).IsStocked&&HasStockPolicy(SiteStored(site)))issues.Add(new("isStocked","StockPolicyNotApplicable","Non-stock/service site policy cannot contain inventory stocking fields."));Capture(issues,()=>Quantities(site.SafetyStockQty,site.MinStockQty,site.ReorderPointQty,site.MaxStockQty));Capture(issues,()=>Integral(Part(site.ItemId),SiteStored(site)));Ref(issues,site.SiteId,"Site","siteId",scope.CompanyId);if(site.DefaultWarehouseId.HasValue)Ref(issues,site.DefaultWarehouseId.Value,"Warehouse","defaultWarehouseId",site.SiteId);
        if(site.DefaultPutawayBinId.HasValue) { if(!site.DefaultWarehouseId.HasValue)issues.Add(new("defaultWarehouseId","Required","Warehouse required to validate site bins."));else Bin(issues,site.DefaultPutawayBinId,"defaultPutawayBinId",site.DefaultWarehouseId.Value,"Putaway"); }
        if(site.DefaultPickBinId.HasValue&&!site.DefaultWarehouseId.HasValue)issues.Add(new("defaultWarehouseId","Required","Warehouse required to validate site bins."));
        if(site.DefaultPickBinId.HasValue&&site.DefaultWarehouseId.HasValue)Bin(issues,site.DefaultPickBinId,"defaultPickBinId",site.DefaultWarehouseId.Value,"Pick");
        if(site.IsManufacturable&&Part(site.ItemId).ItemType!=ItemType.Manufactured)issues.Add(new("isManufacturable","IncompatibleClassification","Manufacturable site enablement requires a manufactured part."));return new(issues.Count==0,issues);
    }
    private void Bin(List<ValidationIssue> issues,Guid? id,string field,Guid warehouse,string use)
    {
        if(!id.HasValue)return;Ref(issues,id.Value,"Bin",field,warehouse);var row=References.SingleOrDefault(x=>x.Id==id&&x.Kind=="Bin");
        // Published StorageBinType values; unknown types block eligibility.
        if(row?.BinType==null)issues.Add(new(field,"ReferenceNotReady","Bin-use eligibility unknown."));
        else if(use=="Receiving"?row.BinType is not (0 or 3):use=="Shipping"?row.BinType is not (0 or 4):use=="Pick"?row.BinType is not (0 or 1 or 9):row.BinType is not (0 or 2 or 9))issues.Add(new(field,"IncompatibleBin","Bin type is incompatible with the selected use."));
    }
    private ValidationResult ValidateWarehouse(ItemWarehouse warehouse)
    {
        var issues=new List<ValidationIssue>();Capture(issues,()=>Quantities(warehouse.SafetyStockQty,warehouse.MinStockQty,warehouse.ReorderPointQty,warehouse.MaxStockQty));var site=Scoped<ItemSite>().SingleOrDefault(x=>x.CompanyId==scope.CompanyId&&x.Id==warehouse.ItemSiteId&&x.ItemId==warehouse.ItemId);
        if(site==null||!site.IsActive)issues.Add(new("itemSiteId","ReferenceNotReady","Active part site required."));else{Ref(issues,site.SiteId,"Site","itemSiteId",scope.CompanyId);Ref(issues,warehouse.WarehouseId,"Warehouse","warehouseId",site.SiteId);Capture(issues,()=>Quantities(warehouse.SafetyStockQty??site.SafetyStockQty,warehouse.MinStockQty??site.MinStockQty,warehouse.ReorderPointQty??site.ReorderPointQty,warehouse.MaxStockQty??site.MaxStockQty));}
        Capture(issues,()=>Integral(Part(warehouse.ItemId),WarehouseStored(warehouse)));
        Bin(issues,warehouse.DefaultPutawayBinId,"defaultPutawayBinId",warehouse.WarehouseId,"Putaway");Bin(issues,warehouse.DefaultPickBinId,"defaultPickBinId",warehouse.WarehouseId,"Pick");Bin(issues,warehouse.DefaultReceivingBinId,"defaultReceivingBinId",warehouse.WarehouseId,"Receiving");Bin(issues,warehouse.DefaultShippingBinId,"defaultShippingBinId",warehouse.WarehouseId,"Shipping");Bin(issues,warehouse.FixedBinId,"fixedBinId",warehouse.WarehouseId,"Storage");return new(issues.Count==0,issues);
    }
    private static PolicySave SiteStored(ItemSite s)=>new(s.SiteId,null,s.IsActive,s.IsStocked,s.IsPurchasable,s.IsSellable,s.IsManufacturable,s.SafetyStockQty,s.MinStockQty,s.ReorderPointQty,s.MaxStockQty,s.LeadTimeDays,s.DefaultWarehouseId,s.DefaultPutawayBinId,s.DefaultPickBinId);
    private static PolicySave WarehouseStored(ItemWarehouse w)=>new(w.WarehouseId,w.ItemSiteId,w.IsActive,w.IsStocked,SafetyStockQty:w.SafetyStockQty,MinStockQty:w.MinStockQty,ReorderPointQty:w.ReorderPointQty,MaxStockQty:w.MaxStockQty,DefaultPutawayBinId:w.DefaultPutawayBinId,DefaultPickBinId:w.DefaultPickBinId,DefaultReceivingBinId:w.DefaultReceivingBinId,DefaultShippingBinId:w.DefaultShippingBinId,FixedBinId:w.FixedBinId,PickStrategy:w.PickStrategy?.ToString(),PutawayStrategy:w.PutawayStrategy?.ToString());
    private PolicyDto SiteDto(ItemSite s)
    {
        var stored=SiteStored(s);var part=Part(s.ItemId);var effective=stored with{LeadTimeDays=s.LeadTimeDays??part.ProcurementLeadTimeDays};return new(s.Id,s.Version,s.ItemId,"Site",stored,effective,new Dictionary<string,string>{{"leadTimeDays",s.LeadTimeDays.HasValue?"Site":"Part"}},ValidateSite(s),new[]{Reference(s.SiteId,"Site")}.Concat(s.DefaultWarehouseId.HasValue?new[]{Reference(s.DefaultWarehouseId.Value,"Warehouse")}:Array.Empty<ReferenceDto>()).ToList());
    }
    private PolicyDto WarehouseDto(ItemWarehouse w)
    {
        var stored=WarehouseStored(w);var site=Scoped<ItemSite>().SingleOrDefault(x=>x.Id==w.ItemSiteId&&x.CompanyId==scope.CompanyId);var effective=stored with{IsPurchasable=site?.IsPurchasable??false,IsSellable=site?.IsSellable??false,IsManufacturable=site?.IsManufacturable??false,SafetyStockQty=w.SafetyStockQty??site?.SafetyStockQty,MinStockQty=w.MinStockQty??site?.MinStockQty,ReorderPointQty=w.ReorderPointQty??site?.ReorderPointQty,MaxStockQty=w.MaxStockQty??site?.MaxStockQty,LeadTimeDays=site?.LeadTimeDays??Part(w.ItemId).ProcurementLeadTimeDays};
        var sources=new Dictionary<string,string>{{"isStocked","Warehouse (explicit override)"},{"isPurchasable","Site (not stored at Warehouse)"},{"isSellable","Site (not stored at Warehouse)"},{"isManufacturable","Site (not stored at Warehouse)"},{"safetyStockQty",w.SafetyStockQty.HasValue?"Warehouse":"Site"},{"minStockQty",w.MinStockQty.HasValue?"Warehouse":"Site"},{"reorderPointQty",w.ReorderPointQty.HasValue?"Warehouse":"Site"},{"maxStockQty",w.MaxStockQty.HasValue?"Warehouse":"Site"},{"leadTimeDays",site?.LeadTimeDays.HasValue==true?"Site":"Part"}};return new(w.Id,w.Version,w.ItemId,"Warehouse",stored,effective,sources,ValidateWarehouse(w),new[]{Reference(w.WarehouseId,"Warehouse")}.Concat(new[]{w.DefaultPutawayBinId,w.DefaultPickBinId,w.DefaultReceivingBinId,w.DefaultShippingBinId,w.FixedBinId}.Where(x=>x.HasValue).Select(x=>Reference(x!.Value,"Bin"))).ToList());
    }
    public PageResult<PolicyDto> PolicyList(Guid partId,bool sites,ListRequest b)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");Part(partId);var size=Api.PageSize(b.PageSize);var page=Math.Max(1,b.Page);List<PolicyDto> rows;
        if(sites){var q=Scoped<ItemSite>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId);if(!b.IncludeInactive)q=q.Where(x=>x.IsActive);if(b.Ids!=null){var ids=ParseIds(b.Ids);q=q.Where(x=>ids.Contains(x.Id));}rows=q.OrderBy(x=>x.SiteId).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList().Select(SiteDto).ToList();}
        else{var q=Scoped<ItemWarehouse>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId);if(!b.IncludeInactive)q=q.Where(x=>x.IsActive);if(b.Ids!=null){var ids=ParseIds(b.Ids);q=q.Where(x=>ids.Contains(x.Id));}rows=q.OrderBy(x=>x.WarehouseId).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList().Select(WarehouseDto).ToList();}return new(rows.Take(size).ToList(),page,size,rows.Count>size);
    }
    public PolicyDto PolicyGet(Guid partId,bool sites,Guid id,HttpContext context)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");Part(partId);var dto=sites?SiteDto(Scoped<ItemSite>().SingleOrDefault(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId&&x.Id==id)??throw new ApiException(404,"PolicyNotFound","Policy not found.")):WarehouseDto(Scoped<ItemWarehouse>().SingleOrDefault(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId&&x.Id==id)??throw new ApiException(404,"PolicyNotFound","Policy not found."));Api.SetEtag(context,dto.Version);return dto;
    }
    public Task<PolicyDto> PolicySave(Guid partId,bool sites,Guid? id,PolicySave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,id.HasValue?"Inventory.Items.Policies.Edit":"Inventory.Items.Policies.Assign");var part=Part(partId);if(!Capabilities(part).IsStocked)Error(!sites||HasStockPolicy(body),"StockPolicyNotApplicable","isStocked","Non-stock/service parts cannot assign warehouses or inventory stocking fields; optional site policy must be non-stock.");Integral(part,body);Quantities(body.SafetyStockQty,body.MinStockQty,body.ReorderPointQty,body.MaxStockQty);Error(body.LeadTimeDays<0,"NonnegativeRequired","leadTimeDays","Lead time cannot be negative.");if(part.SetupStatus==PartSetupStatus.Archived)throw new ApiException(409,"Archived","Archived parent.");PolicyDto dto;
        if(sites)
        {
            Error(body.ItemSiteId.HasValue||body.DefaultReceivingBinId.HasValue||body.DefaultShippingBinId.HasValue||body.FixedBinId.HasValue||body.PickStrategy!=null||body.PutawayStrategy!=null,"WarehousePolicyOnly","itemSiteId","Warehouse-only policy fields cannot be saved on a site.");
            var s=id.HasValue?Scoped<ItemSite>().SingleOrDefault(x=>x.Id==id&&x.ItemId==partId&&x.CompanyId==scope.CompanyId)??throw new ApiException(404,"PolicyNotFound","Site policy missing."):New(new ItemSite{CompanyId=scope.CompanyId,ItemId=partId});Api.RequireVersion(context,id.HasValue?s.Version:part.Version);Error(Scoped<ItemSite>().Any(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId&&x.SiteId==body.ReferenceId&&x.Id!=s.Id),"DuplicateAssignment","referenceId","Site already assigned.");s.SiteId=body.ReferenceId;s.IsActive=body.IsActive;s.IsStocked=body.IsStocked??Capabilities(part).IsStocked;s.IsPurchasable=body.IsPurchasable;s.IsSellable=body.IsSellable;s.IsManufacturable=body.IsManufacturable;s.SafetyStockQty=body.SafetyStockQty;s.MinStockQty=body.MinStockQty;s.ReorderPointQty=body.ReorderPointQty;s.MaxStockQty=body.MaxStockQty;s.LeadTimeDays=body.LeadTimeDays;s.DefaultWarehouseId=body.DefaultWarehouseId;s.DefaultPutawayBinId=body.DefaultPutawayBinId;s.DefaultPickBinId=body.DefaultPickBinId;if(id.HasValue)Change(s);else store.Add(s);dto=SiteDto(s);
        }
        else
        {
            Error(!body.IsPurchasable||!body.IsSellable||body.IsManufacturable,"OwnedBySite","isPurchasable","Purchase, sales and manufacturing flags are maintained on the part-site policy, not the warehouse.");
            Error(body.LeadTimeDays.HasValue||body.DefaultWarehouseId.HasValue,"OwnedBySite","leadTimeDays","Lead time and default warehouse are maintained on the part-site policy.");
            Error(!body.ItemSiteId.HasValue,"Required","itemSiteId","Part site required.");Error(!Scoped<ItemSite>().Any(x=>x.Id==body.ItemSiteId&&x.ItemId==partId&&x.CompanyId==scope.CompanyId),"ReferenceNotReady","itemSiteId","Owned part-site assignment is required.");var w=id.HasValue?Scoped<ItemWarehouse>().SingleOrDefault(x=>x.Id==id&&x.ItemId==partId&&x.CompanyId==scope.CompanyId)??throw new ApiException(404,"PolicyNotFound","Warehouse policy missing."):New(new ItemWarehouse{CompanyId=scope.CompanyId,ItemId=partId});Api.RequireVersion(context,id.HasValue?w.Version:part.Version);Error(Scoped<ItemWarehouse>().Any(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId&&x.WarehouseId==body.ReferenceId&&x.Id!=w.Id),"DuplicateAssignment","referenceId","Warehouse already assigned.");w.WarehouseId=body.ReferenceId;w.ItemSiteId=body.ItemSiteId!.Value;w.IsActive=body.IsActive;w.IsStocked=body.IsStocked??true;w.SafetyStockQty=body.SafetyStockQty;w.MinStockQty=body.MinStockQty;w.ReorderPointQty=body.ReorderPointQty;w.MaxStockQty=body.MaxStockQty;w.DefaultPutawayBinId=body.DefaultPutawayBinId;w.DefaultPickBinId=body.DefaultPickBinId;w.DefaultReceivingBinId=body.DefaultReceivingBinId;w.DefaultShippingBinId=body.DefaultShippingBinId;w.FixedBinId=body.FixedBinId;w.PickStrategy=body.PickStrategy==null?null:EnumValue<PickStrategy>(body.PickStrategy,"pickStrategy");w.PutawayStrategy=body.PutawayStrategy==null?null:EnumValue<PutawayStrategy>(body.PutawayStrategy,"putawayStrategy");if(id.HasValue)Change(w);else store.Add(w);dto=WarehouseDto(w);Quantities(dto.Effective.SafetyStockQty,dto.Effective.MinStockQty,dto.Effective.ReorderPointQty,dto.Effective.MaxStockQty);
        }
        // Active setup cannot silently retain invalid projected references.
        if(part.SetupStatus==PartSetupStatus.Active&&body.IsActive&&!dto.Validation.IsReady){var issue=dto.Validation.Issues[0];throw new ApiException(422,issue.Code,issue.Message,issue.Field);}Change(part);part.SetupStatus=PartSetupStatus.Draft;await store.SaveChangesAsync(token);await Publish(part,token);Api.SetEtag(context,dto.Version);return dto;
    },ct);
}
