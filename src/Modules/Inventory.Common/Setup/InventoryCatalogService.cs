using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Common.Setup;

public sealed partial class InventoryCatalogService(IModuleStore<InventoryCommonModule> store,IRequestScope scope)
{
    private IQueryable<UnitOfMeasure> Uoms=>store.Query<UnitOfMeasure>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId);
    private IQueryable<UnitOfMeasureConversion> Conversions=>store.Query<UnitOfMeasureConversion>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&(x.CompanyId==Guid.Empty||x.CompanyId==scope.CompanyId));
    private IQueryable<Warehouse> Warehouses=>store.Query<Warehouse>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private IQueryable<StorageLocation> Locations=>store.Query<StorageLocation>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private IQueryable<StorageBin> Bins=>store.Query<StorageBin>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private IQueryable<InventoryScopeReference> ScopeRefs=>store.Query<InventoryScopeReference>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private IQueryable<InventoryPartReference> PartRefs=>store.Query<InventoryPartReference>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private IQueryable<Warehouse> EligibleWarehouses=>Warehouses.Where(x=>x.IsActive&&!x.IsDeleted&&ScopeRefs.Any(r=>r.Id==scope.CompanyId&&r.Kind=="Company"&&r.IsActive&&!r.IsDeleted)&&ScopeRefs.Any(r=>r.Id==x.SiteId&&r.Kind=="Site"&&r.IsActive&&!r.IsDeleted));
    public IQueryable<InventoryDto> Query(string resource)
    {
        var u=Uoms;var c=Conversions;var w=Warehouses;var l=Locations;var b=Bins;var ew=EligibleWarehouses;var sr=ScopeRefs;var pr=PartRefs;
        return resource switch
        {
            "uoms"=>u.Select(x=>new InventoryDto {Id=x.Id,Kind="Uom",Code=x.Code,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,IsEligible=x.IsActive&&!x.IsDeleted,Version=x.Version,UomClass=(int)x.UomClass,DecimalPlaces=x.DecimalPlaces,Symbol=x.Symbol}),
            "uom-conversions"=>c.Select(x=>new InventoryDto {Id=x.Id,Kind="Conversion",Code=x.BaseUomId.ToString()+"->"+x.TargetUomId.ToString(),Name=x.Description??"Conversion",CompanyId=x.CompanyId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,BaseUomId=x.BaseUomId,TargetUomId=x.TargetUomId,ItemId=x.ItemId,ConversionFactor=x.ConversionFactor,IsEligible=x.IsActive&&!x.IsDeleted&&u.Any(y=>y.Id==x.BaseUomId&&y.IsActive&&!y.IsDeleted)&&u.Any(y=>y.Id==x.TargetUomId&&y.IsActive&&!y.IsDeleted)&&(x.ItemId==null||pr.Any(y=>y.Id==x.ItemId&&y.SetupStatus!="Archived"))}),
            "warehouses"=>w.Select(x=>new InventoryDto {Id=x.Id,Kind="Warehouse",Code=x.Code,Name=x.Name,CompanyId=x.CompanyId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,SiteId=x.SiteId,WarehouseType=(int)x.WarehouseType,IsEligible=ew.Any(y=>y.Id==x.Id),ScopeSourceVersion=sr.Where(y=>y.Id==x.SiteId&&y.Kind=="Site").Select(y=>(long?)y.Version).FirstOrDefault(),ScopeObservedAt=sr.Where(y=>y.Id==x.SiteId&&y.Kind=="Site").Select(y=>(DateTimeOffset?)y.ObservedAt).FirstOrDefault()}),
            "storage-locations"=>l.Select(x=>new InventoryDto {Id=x.Id,Kind="Location",Code=x.Code,Name=x.Name??x.Code,CompanyId=x.CompanyId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,WarehouseId=x.WarehouseId,SiteId=w.Where(y=>y.Id==x.WarehouseId).Select(y=>(Guid?)y.SiteId).FirstOrDefault(),IsEligible=x.IsActive&&!x.IsDeleted&&ew.Any(y=>y.Id==x.WarehouseId)}),
            "bins"=>b.Select(x=>new InventoryDto {Id=x.Id,Kind="Bin",Code=x.Code,Name=x.Name??x.Code,CompanyId=x.CompanyId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,WarehouseId=x.WarehouseId,StorageLocationId=x.StorageLocationId,SiteId=w.Where(y=>y.Id==x.WarehouseId).Select(y=>(Guid?)y.SiteId).FirstOrDefault(),BinType=(int)x.BinType,MaxWeightCapacity=x.MaxWeightCapacity,MaxVolumeCapacity=x.MaxVolumeCapacity,MaxItemQuantity=x.MaxItemQuantity,MaxSkuCount=x.MaxSkuCount,IsEligible=x.IsActive&&!x.IsDeleted&&ew.Any(y=>y.Id==x.WarehouseId)&&l.Any(y=>y.Id==x.StorageLocationId&&y.WarehouseId==x.WarehouseId&&y.IsActive&&!y.IsDeleted)}),
            _=>throw new ApiException(404,"UnknownCatalog","Unknown catalog.")
        };
    }
    public async Task<PageResult<InventoryDto>> List(string resource,InventoryQuery r,bool options,CancellationToken ct)
    {
        Api.RequirePermission(scope,"inventory."+resource+".read");var q=Query(resource);
        if(options)q=q.Where(x=>x.IsEligible);else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive&&!x.IsDeleted);
        if(!string.IsNullOrWhiteSpace(r.Search)){var s=r.Search.Trim();q=q.Where(x=>x.Code.Contains(s)||x.Name.Contains(s));}
        if(r.SiteId.HasValue)q=q.Where(x=>x.SiteId==r.SiteId);
        if(r.WarehouseId.HasValue)q=q.Where(x=>x.WarehouseId==r.WarehouseId);
        if(r.StorageLocationId.HasValue)q=q.Where(x=>x.StorageLocationId==r.StorageLocationId);
        if(r.BaseUomId.HasValue)q=q.Where(x=>x.BaseUomId==r.BaseUomId);
        if(r.TargetUomId.HasValue)q=q.Where(x=>x.TargetUomId==r.TargetUomId);
        if(r.ItemId.HasValue)q=q.Where(x=>x.ItemId==r.ItemId||x.ItemId==null);
        if(r.UomClass.HasValue)q=q.Where(x=>x.UomClass==(int)r.UomClass);
        if(r.BinType.HasValue)q=q.Where(x=>x.BinType==(int)r.BinType);
        var size=Api.PageSize(r.PageSize);return Api.Page(await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,size)).Take(size+1).ToListAsync(ct),r.Page,size);
    }
    public async Task<InventoryDto> Get(string resource,Guid id,CancellationToken ct)
    {Api.RequirePermission(scope,"inventory."+resource+".read");return await Query(resource).SingleOrDefaultAsync(x=>x.Id==id,ct)??throw new ApiException(404,"NotFound","Catalog record not found.");}
    public async Task<List<InventoryDto>> Hydrate(string resource,Guid[] ids,CancellationToken ct)
    {Api.RequirePermission(scope,"inventory."+resource+".read");if(ids.Length>100)throw new ApiException(422,"BatchTooLarge","At most 100 IDs are allowed.","Ids");return await Query(resource).Where(x=>ids.Contains(x.Id)).OrderBy(x=>x.Code).ThenBy(x=>x.Id).ToListAsync(ct);}

    public Task<InventoryDto> Save(string resource,InventoryWrite r,bool create,bool archive,HttpContext context,CancellationToken ct)
    {
        Api.RequirePermission(scope,"inventory."+resource+"."+(archive?"archive":create?"create":"update"));
        return store.WriteAsync(async token=>
        {
            BaseEntity e=resource switch
            {
                "uoms"=>create?new UnitOfMeasure():await Uoms.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),
                "uom-conversions"=>create?new UnitOfMeasureConversion():await Conversions.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),
                "warehouses"=>create?new Warehouse{CompanyId=scope.CompanyId}:await Warehouses.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),
                "storage-locations"=>create?new StorageLocation{CompanyId=scope.CompanyId}:await Locations.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),
                "bins"=>create?new StorageBin{CompanyId=scope.CompanyId}:await Bins.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),
                _=>throw Missing()
            };
            if(create){e.Id=Guid.CreateVersion7();e.TenantId=scope.TenantId;e.CreatedAt=DateTime.UtcNow;e.CreatedBy=scope.UserId;e.Version=1;}
            else {Api.RequireVersion(context,e.Version);if(e.IsDeleted&&!archive)throw new ApiException(409,"Archived","Archived records cannot be edited.");e.Version=checked(e.Version+1);e.ModifiedAt=DateTime.UtcNow;e.ModifiedBy=scope.UserId;}
            if(!archive)await Apply(e,r,create,token);
            else {e.IsDeleted=true;e.DeletedAt=DateTime.UtcNow;e.DeletedBy=scope.UserId;switch(e){case UnitOfMeasure x:x.IsActive=false;break;case UnitOfMeasureConversion x:x.IsActive=false;break;case Warehouse x:x.IsActive=false;break;case StorageLocation x:x.IsActive=false;break;case StorageBin x:x.IsActive=false;break;}}
            if(create)switch(e){case UnitOfMeasure x:store.Add(x);break;case UnitOfMeasureConversion x:store.Add(x);break;case Warehouse x:store.Add(x);break;case StorageLocation x:store.Add(x);break;case StorageBin x:store.Add(x);break;}
            var snapshot=await Snapshot(e,token);
            await store.PublishAsync(snapshot,token);await store.SaveChangesAsync(token);
            // Query only this owner after saving, within the same transaction; DTO reflects normalized authoritative values.
            return await Query(resource).SingleAsync(x=>x.Id==e.Id,token);
        },ct);
    }
    private static ApiException Missing()=>new(404,"NotFound","Catalog record not found.");
    private async Task Apply(BaseEntity e,InventoryWrite r,bool create,CancellationToken ct)
    {
        var code=e is UnitOfMeasureConversion?"":Api.NormalizeCode(r.Code,e is UnitOfMeasure?20:50);
        var name=r.Name?.Trim()??"";
        if(e is not UnitOfMeasureConversion&&name.Length is <1 or >200)throw new ApiException(422,"NameRequired","Name must contain 1 to 200 characters.","Name");
        switch(e)
        {
            case UnitOfMeasure x:
                if(name.Length>100||r.Symbol?.Length>10)throw new ApiException(422,"UomTextTooLong","UOM name maximum is 100; symbol maximum is 10.");
                if(!Enum.IsDefined(r.UomClass)||r.DecimalPlaces is <0 or >6)throw new ApiException(422,"InvalidUomPrecision","Known class and precision 0 to 6 are required.");
                if(await Uoms.AnyAsync(y=>y.Code==code&&y.Id!=x.Id,ct))throw new ApiException(409,"DuplicateCode","UOM code is reserved.","Code");
                if(!create&&(x.UomClass!=r.UomClass||x.DecimalPlaces!=r.DecimalPlaces))throw new ApiException(409,"UomDefinitionImmutable","Create a new UOM; operational use evidence is not available for changing class/precision.");
                x.Code=code;x.Name=name;x.Symbol=r.Symbol?.Trim();x.UomClass=r.UomClass;x.DecimalPlaces=r.DecimalPlaces;x.IsActive=r.IsActive;break;
            case UnitOfMeasureConversion x:
                if(r.ConversionFactor<=0||r.ConversionFactor>999999999999m||decimal.Round(r.ConversionFactor,6)!=r.ConversionFactor)throw new ApiException(422,"InvalidConversionFactor","Factor must be positive, fit decimal(18,6), and have at most 6 decimal places.","ConversionFactor");
                if(r.BaseUomId==r.TargetUomId)throw new ApiException(422,"IdentityConversion","Use identity conversion directly; source and target must differ.");
                var source=await Uoms.SingleOrDefaultAsync(y=>y.Id==r.BaseUomId,ct);var target=await Uoms.SingleOrDefaultAsync(y=>y.Id==r.TargetUomId,ct);
                if(source==null||target==null)throw new ApiException(422,"UomNotFound","Both UOMs must belong to the current tenant.");
                if(r.IsActive&&(!source.IsActive||source.IsDeleted||!target.IsActive||target.IsDeleted))throw new ApiException(422,"UomNotEligible","Both UOMs must be active.");
                Guid company=Guid.Empty;
                if(r.ItemId.HasValue)
                {
                    var part=await PartRefs.SingleOrDefaultAsync(y=>y.Id==r.ItemId,ct)??throw new ApiException(422,"ReferenceNotReady","Part reference has not been observed in this company.","ItemId");
                    if(r.IsActive&&part.SetupStatus=="Archived")throw new ApiException(422,"PartNotEligible","An archived part cannot receive an active conversion.","ItemId");
                    if(part.BaseUomId!=r.BaseUomId&&part.BaseUomId!=r.TargetUomId)throw new ApiException(422,"IncompatibleUom","Item-specific conversion must directly connect the part base UOM.");
                    company=scope.CompanyId;
                }
                else if(source.UomClass!=target.UomClass)throw new ApiException(422,"IncompatibleUom","Global conversions require the same dimensional class; packing conversions require a scoped part.");
                if(!create&&(x.BaseUomId!=r.BaseUomId||x.TargetUomId!=r.TargetUomId||x.ItemId!=r.ItemId))throw new ApiException(409,"ConversionScopeImmutable","Conversion direction/item scope cannot change; archive and create another.");
                if(await Conversions.AnyAsync(y=>y.Id!=x.Id&&y.BaseUomId==r.BaseUomId&&y.TargetUomId==r.TargetUomId&&y.ItemId==r.ItemId,ct))throw new ApiException(409,"AmbiguousConversion","Conversion direction is already reserved for this item/global scope.");
                if(await Conversions.AnyAsync(y=>y.Id!=x.Id&&y.BaseUomId==r.TargetUomId&&y.TargetUomId==r.BaseUomId&&y.ItemId==r.ItemId&&y.IsActive&&!y.IsDeleted,ct))throw new ApiException(409,"AmbiguousConversion","Do not maintain opposing directions; consumers may invert the one explicit factor.");
                if(name.Length>200)throw new ApiException(422,"NameTooLong","Conversion description maximum is 200.");
                x.CompanyId=company;x.ItemScopeId=r.ItemId??Guid.Empty;x.PairUomLowId=r.BaseUomId.CompareTo(r.TargetUomId)<0?r.BaseUomId:r.TargetUomId;x.PairUomHighId=r.BaseUomId.CompareTo(r.TargetUomId)<0?r.TargetUomId:r.BaseUomId;x.BaseUomId=r.BaseUomId;x.TargetUomId=r.TargetUomId;x.ItemId=r.ItemId;x.ConversionFactor=r.ConversionFactor;x.Description=string.IsNullOrEmpty(name)?null:name;x.IsActive=r.IsActive;break;
            case Warehouse x:
                if(!Enum.IsDefined(r.WarehouseType))throw new ApiException(422,"InvalidWarehouseType","Unknown warehouse type.");
                if(!create&&x.SiteId!=r.SiteId)throw new ApiException(409,"WarehouseSiteImmutable","Warehouse site cannot change after creation.");
                if(r.IsActive)await RequireSite(r.SiteId,ct);
                else if(!await ScopeRefs.AnyAsync(y=>y.Id==r.SiteId&&y.Kind=="Site",ct))throw new ApiException(422,"ReferenceNotReady","Site reference is unknown.","SiteId");
                if(await Warehouses.AnyAsync(y=>y.Code==code&&y.Id!=x.Id,ct))throw new ApiException(409,"DuplicateCode","Warehouse code is reserved.");
                x.Code=code;x.Name=name;x.SiteId=r.SiteId;x.WarehouseType=r.WarehouseType;x.IsActive=r.IsActive;break;
            case StorageLocation x:
                if(!create&&x.WarehouseId!=r.WarehouseId)throw new ApiException(409,"LocationWarehouseImmutable","Location warehouse cannot change.");
                await RequireWarehouse(r.WarehouseId,r.IsActive,ct);
                if(await Locations.AnyAsync(y=>y.WarehouseId==r.WarehouseId&&y.Code==code&&y.Id!=x.Id,ct))throw new ApiException(409,"DuplicateCode","Location code is reserved in this warehouse.");
                x.Code=code;x.Name=name;x.WarehouseId=r.WarehouseId;x.IsActive=r.IsActive;break;
            case StorageBin x:
                if(!Enum.IsDefined(r.BinType))throw new ApiException(422,"InvalidBinType","Unknown bin type.");
                if(!create&&(x.WarehouseId!=r.WarehouseId||x.StorageLocationId!=r.StorageLocationId))throw new ApiException(409,"BinParentImmutable","Bin warehouse/location cannot change.");
                await RequireWarehouse(r.WarehouseId,r.IsActive,ct);
                if(!await Locations.AnyAsync(y=>y.Id==r.StorageLocationId&&y.WarehouseId==r.WarehouseId&&(!r.IsActive||(y.IsActive&&!y.IsDeleted)),ct))throw new ApiException(422,"LocationNotEligible","Location must belong to this warehouse and be active for an active bin.","StorageLocationId");
                if(await Bins.AnyAsync(y=>y.WarehouseId==r.WarehouseId&&y.Code==code&&y.Id!=x.Id,ct))throw new ApiException(409,"DuplicateCode","Bin code is reserved in this warehouse.");
                if(r.MaxWeightCapacity<=0||r.MaxVolumeCapacity<=0||r.MaxItemQuantity<=0||r.MaxSkuCount<=0)throw new ApiException(422,"InvalidCapacity","Configured capacities and SKU count must be positive.");
                if(r.MaxWeightCapacity>=1000000000m||r.MaxVolumeCapacity>=1000000000m||r.MaxItemQuantity>=100000000000000m||r.MaxWeightCapacity.HasValue&&decimal.Round(r.MaxWeightCapacity.Value,3)!=r.MaxWeightCapacity||r.MaxVolumeCapacity.HasValue&&decimal.Round(r.MaxVolumeCapacity.Value,3)!=r.MaxVolumeCapacity||r.MaxItemQuantity.HasValue&&decimal.Round(r.MaxItemQuantity.Value,4)!=r.MaxItemQuantity)throw new ApiException(422,"CapacityPrecision","Weight/volume use decimal(12,3); quantity uses decimal(18,4).");
                x.Code=code;x.Name=name;x.WarehouseId=r.WarehouseId;x.StorageLocationId=r.StorageLocationId;x.BinType=r.BinType;x.IsActive=r.IsActive;x.MaxWeightCapacity=r.MaxWeightCapacity;x.MaxVolumeCapacity=r.MaxVolumeCapacity;x.MaxItemQuantity=r.MaxItemQuantity;x.MaxSkuCount=r.MaxSkuCount;break;
        }
    }
    private async Task RequireSite(Guid siteId,CancellationToken ct)
    {
        if(!await ScopeRefs.AnyAsync(x=>x.Id==scope.CompanyId&&x.Kind=="Company"&&x.IsActive&&!x.IsDeleted,ct)||!await ScopeRefs.AnyAsync(x=>x.Id==siteId&&x.Kind=="Site"&&x.IsActive&&!x.IsDeleted,ct))throw new ApiException(422,"ReferenceNotReady","Active company and site reference snapshots are required in this scope.","SiteId");
    }
    private async Task RequireWarehouse(Guid id,bool active,CancellationToken ct)
    {if(!await (active?EligibleWarehouses:Warehouses).AnyAsync(x=>x.Id==id,ct))throw new ApiException(422,"WarehouseNotEligible","Warehouse must belong to this company and be active/ready for active children.","WarehouseId");}

    private async Task<InventoryReferenceChangedV1> Snapshot(BaseEntity e,CancellationToken ct)
    {
        var company=Guid.Empty;string kind,code,name;bool active;Guid? site=null,warehouse=null,location=null,from=null,to=null,item=null;decimal? factor=null,weight=null,volume=null,qty=null;int? uclass=null,precision=null,binType=null,whType=null,skus=null;
        switch(e)
        {
            case UnitOfMeasure x:kind="Uom";code=x.Code;name=x.Name;active=x.IsActive;uclass=(int)x.UomClass;precision=x.DecimalPlaces;break;
            case UnitOfMeasureConversion x:kind="Conversion";code=x.BaseUomId+"->"+x.TargetUomId;name=x.Description??"Conversion";active=x.IsActive;company=x.CompanyId;from=x.BaseUomId;to=x.TargetUomId;item=x.ItemId;factor=x.ConversionFactor;break;
            case Warehouse x:kind="Warehouse";code=x.Code;name=x.Name;active=x.IsActive;company=x.CompanyId;site=x.SiteId;whType=(int)x.WarehouseType;break;
            case StorageLocation x:kind="Location";code=x.Code;name=x.Name??x.Code;active=x.IsActive;company=x.CompanyId;warehouse=x.WarehouseId;site=await Warehouses.Where(y=>y.Id==x.WarehouseId).Select(y=>(Guid?)y.SiteId).SingleAsync(ct);break;
            case StorageBin x:kind="Bin";code=x.Code;name=x.Name??x.Code;active=x.IsActive;company=x.CompanyId;warehouse=x.WarehouseId;location=x.StorageLocationId;site=await Warehouses.Where(y=>y.Id==x.WarehouseId).Select(y=>(Guid?)y.SiteId).SingleAsync(ct);binType=(int)x.BinType;weight=x.MaxWeightCapacity;volume=x.MaxVolumeCapacity;qty=x.MaxItemQuantity;skus=x.MaxSkuCount;break;
            default:throw Missing();
        }
        return new InventoryReferenceChangedV1 {EventId=Guid.CreateVersion7(),TenantId=e.TenantId,CompanyId=company,Id=e.Id,Version=e.Version,Kind=kind,Code=code,Name=name,IsActive=active,IsDeleted=e.IsDeleted,SiteId=site,WarehouseId=warehouse,StorageLocationId=location,BaseUomId=from,TargetUomId=to,ItemId=item,ConversionFactor=factor,UomClass=uclass,DecimalPlaces=precision,BinType=binType,WarehouseType=whType,MaxWeightCapacity=weight,MaxVolumeCapacity=volume,MaxItemQuantity=qty,MaxSkuCount=skus};
    }
    public object Metadata(string resource)
    {
        Api.RequirePermission(scope,"inventory."+resource+".read");
        return new {Resource=resource,Fields=new {Code=new {Required=resource!="uom-conversions",MinLength=1,MaxLength=resource=="uoms"?20:50,Normalization="TrimUpper"},Name=new{Required=resource!="uom-conversions",MinLength=1,MaxLength=resource=="uoms"?100:200},DecimalPlaces=new{Min=0,Max=6},ConversionFactor=new{ExclusiveMin=0,Precision=18,Scale=6},Capacities=new{ExclusiveMin=0,WeightVolumePrecision=12,WeightVolumeScale=3,QuantityPrecision=18,QuantityScale=4}},UomClasses=Enum.GetNames<UomClass>(),WarehouseTypes=Enum.GetNames<WarehouseType>(),BinTypes=Enum.GetNames<StorageBinType>(),PermissionPrefix="inventory."+resource,Actions=new[]{"create","update","archive"},Scope=resource=="uoms"?"TenantGlobal":resource=="uom-conversions"?"TenantGlobalOrItemCompany":"Company",ParentRelations="Site -> Warehouse -> StorageLocation -> Bin (immutable after creation)",Invalidates=new[]{"SiteId:WarehouseId,StorageLocationId,BinId","WarehouseId:StorageLocationId,BinId","StorageLocationId:BinId"},ConversionSelection="Direct item conversion overrides direct global; inverse allowed; no inferred multi-hop paths",ProjectionReadiness="Unknown/inactive company, site or part is ineligible; source versions retained",LookupUrls=new[]{"/api/v1/sites/options","/api/v1/warehouses/options","/api/v1/storage-locations/options","/api/v1/bins/options","/api/v1/uoms/options"}};
    }
}
