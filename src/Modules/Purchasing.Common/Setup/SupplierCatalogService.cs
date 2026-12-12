using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Purchasing.Common.Setup;
public sealed partial class SupplierCatalogService(IModuleStore<PurchasingCommonModule> store,IRequestScope scope)
{
 private IQueryable<SupplySupplier> Suppliers=>store.Query<SupplySupplier>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
 private IQueryable<SupplierService> Services=>store.Query<SupplierService>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
 private IQueryable<PurchasingCatalogReference> References=>store.Query<PurchasingCatalogReference>().Where(x=>x.TenantId==scope.TenantId&&(x.CompanyId==Guid.Empty||x.CompanyId==scope.CompanyId));
 public IQueryable<SupplierDto> Query(string resource)
 {
  var refs=References;var company=refs.Where(x=>x.Kind=="Company"&&x.Id==scope.CompanyId&&x.CompanyId==scope.CompanyId&&x.IsActive&&!x.IsDeleted);var parents=Suppliers.Where(x=>x.IsActive&&!x.IsDeleted&&x.Status=="Approved");
  return resource switch {
   "suppliers"=>Suppliers.Select(x=>new SupplierDto{Id=x.Id,TenantId=x.TenantId,CompanyId=x.CompanyId,Code=x.Code,Name=x.Name,Version=x.Version,CreatedAt=x.CreatedAt,ModifiedAt=x.ModifiedAt,CreatedBy=x.CreatedBy,ModifiedBy=x.ModifiedBy,CompanySourceVersion=refs.Where(y=>y.Kind=="Company"&&y.Id==scope.CompanyId).Select(y=>(long?)y.Version).FirstOrDefault(),CompanyObservedAt=refs.Where(y=>y.Kind=="Company"&&y.Id==scope.CompanyId).Select(y=>(DateTimeOffset?)y.ObservedAt).FirstOrDefault(),IsActive=x.IsActive,IsDeleted=x.IsDeleted,Status=x.Status,IsEligible=x.IsActive&&!x.IsDeleted&&x.Status=="Approved"&&company.Any()}),
   "supplier-services"=>Services.Select(x=>new SupplierDto{Id=x.Id,TenantId=x.TenantId,CompanyId=x.CompanyId,Code=x.Code,Name=x.Name,Version=x.Version,CreatedAt=x.CreatedAt,ModifiedAt=x.ModifiedAt,CreatedBy=x.CreatedBy,ModifiedBy=x.ModifiedBy,CompanySourceVersion=refs.Where(y=>y.Kind=="Company"&&y.Id==scope.CompanyId).Select(y=>(long?)y.Version).FirstOrDefault(),CompanyObservedAt=refs.Where(y=>y.Kind=="Company"&&y.Id==scope.CompanyId).Select(y=>(DateTimeOffset?)y.ObservedAt).FirstOrDefault(),IsActive=x.IsActive,IsDeleted=x.IsDeleted,Status=x.Status,SupplierId=x.SupplierId,ServiceType=x.ServiceType,CurrencyId=x.CurrencyId,ServiceUomId=x.ServiceUomId,UnitPrice=x.UnitPrice,EffectiveFrom=x.EffectiveFrom,EffectiveTo=x.EffectiveTo,SupplierSourceVersion=Suppliers.Where(y=>y.Id==x.SupplierId).Select(y=>(long?)y.Version).FirstOrDefault(),CurrencySourceVersion=refs.Where(y=>y.Kind=="Currency"&&y.Id==x.CurrencyId).Select(y=>(long?)y.Version).FirstOrDefault(),CurrencyObservedAt=refs.Where(y=>y.Kind=="Currency"&&y.Id==x.CurrencyId).Select(y=>(DateTimeOffset?)y.ObservedAt).FirstOrDefault(),UomSourceVersion=refs.Where(y=>y.Kind=="Uom"&&y.Id==x.ServiceUomId).Select(y=>(long?)y.Version).FirstOrDefault(),UomObservedAt=refs.Where(y=>y.Kind=="Uom"&&y.Id==x.ServiceUomId).Select(y=>(DateTimeOffset?)y.ObservedAt).FirstOrDefault(),IsEligible=x.IsActive&&!x.IsDeleted&&x.Status=="Approved"&&company.Any()&&parents.Any(y=>y.Id==x.SupplierId)&&refs.Any(y=>y.Kind=="Currency"&&y.Id==x.CurrencyId&&y.IsActive&&!y.IsDeleted)&&refs.Any(y=>y.Kind=="Uom"&&y.Id==x.ServiceUomId&&y.IsActive&&!y.IsDeleted)}),
   _=>throw Missing()};
 }
 public async Task<PageResult<SupplierDto>> List(string resource,SupplierQuery r,bool options,CancellationToken ct)
 {
  Api.RequirePermission(scope,"purchasing."+resource+".read");var q=Query(resource);
  if(options)q=q.Where(x=>x.IsEligible);else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive&&!x.IsDeleted);
  if(!string.IsNullOrWhiteSpace(r.Search)){var text=r.Search.Trim();q=q.Where(x=>x.Code.Contains(text)||x.Name.Contains(text));}
  if(r.SupplierId.HasValue)q=q.Where(x=>x.SupplierId==r.SupplierId);if(r.ServiceType.HasValue)q=q.Where(x=>x.ServiceType==r.ServiceType);
  if(r.EffectiveOn.HasValue)q=q.Where(x=>x.EffectiveFrom<=r.EffectiveOn&&(x.EffectiveTo==null||x.EffectiveTo>=r.EffectiveOn));
  var size=Api.PageSize(r.PageSize);return Api.Page(await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,size)).Take(size+1).ToListAsync(ct),r.Page,size);
 }
 public async Task<SupplierDto> Get(string resource,Guid id,CancellationToken ct){Api.RequirePermission(scope,"purchasing."+resource+".read");return await Query(resource).SingleOrDefaultAsync(x=>x.Id==id,ct)??throw Missing();}
 public async Task<List<SupplierDto>> Hydrate(string resource,Guid[] ids,CancellationToken ct){Api.RequirePermission(scope,"purchasing."+resource+".read");if(ids.Length>100)throw new ApiException(422,"BatchTooLarge","Maximum 100 IDs.");return await Query(resource).Where(x=>ids.Contains(x.Id)).OrderBy(x=>x.Code).ThenBy(x=>x.Id).ToListAsync(ct);}
 private static ApiException Missing()=>new(404,"NotFound","Record not found in current company.");
 public Task<SupplierDto> Save(string resource,SupplierWrite r,string action,HttpContext context,CancellationToken ct)
 {
  Api.RequirePermission(scope,"purchasing."+resource+"."+action);
  return store.WriteAsync(async token=>{
   var create=action=="create";SetupEntity e=resource switch {"suppliers"=>create?new SupplySupplier():await Suppliers.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),"supplier-services"=>create?new SupplierService():await Services.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw Missing(),_=>throw Missing()};
   if(create)Api.NewEntity(e,scope);else {Api.RequireVersion(context,e.Version);if(e is SupplySupplier{IsDeleted:true} or SupplierService{IsDeleted:true})throw new ApiException(409,"Archived","Archived records cannot change.");Api.Changed(e,scope);}
   if(action=="archive"){e.IsActive=false;if(e is SupplySupplier p){p.IsDeleted=true;p.Status="Archived";}else if(e is SupplierService s){s.IsDeleted=true;s.Status="Archived";}}
   else if(action=="approve"){
    await RequireReference(scope.CompanyId,"Company",token);
    if(e is SupplySupplier p)p.Status="Approved";
    else if(e is SupplierService s){await ValidateService(s,token);s.Status="Approved";}
   }
   else {
    var code=Api.NormalizeCode(r.Code);var name=r.Name.Trim();if(name.Length is <1 or >200)throw new ApiException(422,"NameRequired","Name must contain 1 to 200 characters.","Name");
    if(e is SupplySupplier p){if(await Suppliers.AnyAsync(x=>x.Code==code&&x.Id!=p.Id,token))throw new ApiException(409,"DuplicateCode","Code is reserved.");if(p.Status=="Approved"&&r.IsActive)await RequireReference(scope.CompanyId,"Company",token);p.Code=code;p.Name=name;p.IsActive=r.IsActive;}
    else if(e is SupplierService s){
     if(await Services.AnyAsync(x=>x.Code==code&&x.Id!=s.Id,token))throw new ApiException(409,"DuplicateCode","Code is reserved.");
     if(!Enum.IsDefined(r.ServiceType)||r.SupplierId==Guid.Empty||r.CurrencyId==Guid.Empty||r.ServiceUomId==Guid.Empty||r.EffectiveFrom==default||r.EffectiveTo<r.EffectiveFrom)throw new ApiException(422,"InvalidOffering","Supplier, currency, UOM, known service type and valid dates are required.");
     if(r.UnitPrice<0||r.UnitPrice>=1000000000000m||decimal.Round(r.UnitPrice,6)!=r.UnitPrice)throw new ApiException(422,"InvalidUnitPrice","Price must be nonnegative decimal(18,6); explicit zero is allowed.","UnitPrice");
     if(!await Suppliers.AnyAsync(x=>x.Id==r.SupplierId,token))throw new ApiException(422,"SupplierNotFound","Supplier must belong to this company.","SupplierId");
     if(s.Status=="Approved"&&(s.SupplierId!=r.SupplierId||s.ServiceType!=r.ServiceType||s.CurrencyId!=r.CurrencyId||s.ServiceUomId!=r.ServiceUomId||s.UnitPrice!=r.UnitPrice||s.EffectiveFrom!=r.EffectiveFrom||s.EffectiveTo!=r.EffectiveTo))throw new ApiException(409,"ApprovedEconomicsImmutable","Create a new dated offering; approved parent, economics and dates are immutable.");
     s.Code=code;s.Name=name;s.SupplierId=r.SupplierId;s.ServiceType=r.ServiceType;s.CurrencyId=r.CurrencyId;s.ServiceUomId=r.ServiceUomId;s.UnitPrice=r.UnitPrice;s.EffectiveFrom=r.EffectiveFrom;s.EffectiveTo=r.EffectiveTo;s.IsActive=r.IsActive;
     if(s.Status=="Approved"&&s.IsActive){await RequireReference(scope.CompanyId,"Company",token);await ValidateService(s,token);}
    }
   }
   if(create){if(e is SupplySupplier p)store.Add(p);else store.Add((SupplierService)e);}
   await store.PublishAsync(Snapshot(e),token);await store.SaveChangesAsync(token);return await Query(resource).SingleAsync(x=>x.Id==e.Id,token);
  },ct);
 }
 private async Task RequireReference(Guid id,string kind,CancellationToken ct){if(!await References.AnyAsync(x=>x.Id==id&&x.Kind==kind&&x.IsActive&&!x.IsDeleted,ct))throw new ApiException(422,"ReferenceNotReady","Active owner reference required: "+kind,kind+"Id");}
 private async Task ValidateService(SupplierService s,CancellationToken ct){if(!await Suppliers.AnyAsync(x=>x.Id==s.SupplierId&&x.IsActive&&!x.IsDeleted&&x.Status=="Approved",ct))throw new ApiException(422,"SupplierNotEligible","Active approved same-company supplier required.","SupplierId");await RequireReference(s.CurrencyId,"Currency",ct);await RequireReference(s.ServiceUomId,"Uom",ct);}
 private static IIntegrationEvent Snapshot(SetupEntity e)=>e switch {
  SupplySupplier x=>new SupplierReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=x.TenantId,CompanyId=x.CompanyId,Id=x.Id,Version=x.Version,Code=x.Code,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Status=x.Status},
  SupplierService x=>new SupplierServiceReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=x.TenantId,CompanyId=x.CompanyId,Id=x.Id,Version=x.Version,Code=x.Code,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Status=x.Status,SupplierId=x.SupplierId,ServiceType=x.ServiceType,CurrencyId=x.CurrencyId,ServiceUomId=x.ServiceUomId,UnitPrice=x.UnitPrice,EffectiveFrom=x.EffectiveFrom,EffectiveTo=x.EffectiveTo},_=>throw Missing()};
 public object Metadata(string resource){Api.RequirePermission(scope,"purchasing."+resource+".read");return new {Resource=resource,Scope="Company",PermissionPrefix="purchasing."+resource,Actions=new[]{"create","update","approve","archive"},Fields=new{Code=new{Required=true,MaxLength=50,Normalization="TrimUpper"},Name=new{Required=true,MaxLength=200},UnitPrice=new{Required=true,ExplicitZeroAllowed=true,Min=0,Precision=18,Scale=6}},ServiceTypes=Enum.GetNames<SupplierServiceType>(),PricingBasis="UnitService",ApprovedImmutable=new[]{"SupplierId","ServiceType","CurrencyId","ServiceUomId","UnitPrice","EffectiveFrom","EffectiveTo"},LookupUrls=new[]{"/api/v1/suppliers/options","/api/v1/currencies/options","/api/v1/uoms/options"},ProjectionReadiness="Unknown references allowed in draft; approval requires active owner snapshots",NoCurrencyConversion=true};}
}
