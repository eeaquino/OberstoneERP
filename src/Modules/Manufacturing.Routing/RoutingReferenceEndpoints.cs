using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing;

public sealed class RoutingReferenceOptionsRequest
{
 public string Kind {get;set;}="";
 public Guid[]? Ids {get;set;}
 public Guid? SupplierId {get;set;}
 public Guid? PartId {get;set;}
 public DateOnly? EffectiveDate {get;set;}
 public string? Search {get;set;}
 public int Page {get;set;}=1;
 public int PageSize {get;set;}=25;
 public bool IncludeInactive {get;set;}
}
public sealed record RoutingReferenceOptionDto(
 Guid Id,string Kind,string? Code,string? Name,long SourceVersion,DateTimeOffset? ObservedAt,
 bool IsActive,bool IsDeleted,string? Status,ReferenceState ReferenceState,bool IsSelectable,IReadOnlyList<string> Reasons,
 Guid? SupplierId=null,long? SupplierVersion=null,Guid? CurrencyId=null,Guid? ServiceUomId=null,
 decimal? UnitPrice=null,string? PricingBasis=null,DateOnly? EffectiveFrom=null,DateOnly? EffectiveTo=null);

/// <summary>Owner-local supplier selectors. IsSelectable is current projected definition eligibility, never a live cross-owner query or a promise of a released route.</summary>
public static class RoutingReferenceOptions
{
 public static async Task<PageResult<RoutingReferenceOptionDto>> ReadAsync(IModuleStore<RoutingModule> store,IRequestScope scope,RoutingReferenceOptionsRequest request,bool hydrate,CancellationToken ct,IProjectionExecutionContext? projectionContext=null)
 {
  Api.RequirePermission(scope,"manufacturing.routing.read");
  if(request.Kind is not("Supplier" or "SupplierService"))throw new ApiException(422,"UnsupportedReferenceKind","Kind must be Supplier or SupplierService.");
  if(request.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs may be selected or hydrated.");
  if(request.Ids?.Any(x=>x==Guid.Empty)==true)throw new ApiException(422,"InvalidReferenceId","Reference identities must not be empty.");
  if(hydrate&&request.Ids is not{Length:>0})throw new ApiException(422,"IdsRequired","Hydration requires 1..100 IDs.");
  if(request.SupplierId==Guid.Empty||request.PartId==Guid.Empty)throw new ApiException(422,"InvalidReferenceFilter","SupplierId and PartId, when provided, must be nonempty identities.");
  var tenant=scope.TenantId;var company=scope.CompanyId;Guid? generation=projectionContext?.Current is null?null:RoutingProjectionScope.Generation(projectionContext,tenant,company);
  var query=store.Query<RoutingReference>().AsNoTracking().Where(x=>x.TenantId==tenant&&(generation==null||x.GenerationId==generation)&&x.CompanyId==company&&x.Owner=="Purchasing"&&x.Kind==request.Kind);
  var explicitIds=request.Ids is{Length:>0};
  if(explicitIds)query=query.Where(x=>request.Ids!.Contains(x.SourceId));else if(!request.IncludeInactive)query=query.Where(x=>x.IsActive);
  if(!explicitIds&&!string.IsNullOrWhiteSpace(request.Search)){var search=request.Search.Trim();query=query.Where(x=>x.Code.Contains(search)||x.Name.Contains(search));}
  // These local snapshots are canonically serialized by RoutingReferenceWriter (PascalCase scalar Guid fields).
  // Filter the exact canonical relation in SQL before bounded paging, then verify its typed value in Option.
  if(!explicitIds&&request.SupplierId.HasValue){if(request.Kind=="Supplier")query=query.Where(x=>x.SourceId==request.SupplierId);else{var relation=$"\"SupplierId\":\"{request.SupplierId.Value:D}\"";query=query.Where(x=>x.Json.Contains(relation));}}
  var size=hydrate?request.Ids!.Distinct().Count():Api.PageSize(request.PageSize);var page=hydrate?1:Api.PageNumber(request.Page);
  var ordered=query.OrderBy(x=>x.Code).ThenBy(x=>x.SourceId);
  var selected=explicitIds?await ordered.Take(100).ToListAsync(ct):await ordered.Skip(Api.PageOffset(page,size)).Take(size+1).ToListAsync(ct);
  var companyRow=await store.Query<RoutingReference>().AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==tenant&&(generation==null||x.GenerationId==generation)&&x.CompanyId==company&&x.Owner=="Scope"&&x.Kind=="Company"&&x.SourceId==company,ct);
  var companySnapshot=Decode<ScopeReferenceChangedV1>(companyRow);
  var supplierIds=selected.Where(x=>request.Kind=="SupplierService").Select(x=>Decode<SupplierServiceReferenceChangedV1>(x)?.SupplierId??Guid.Empty).Distinct().ToArray();
  var suppliers=await store.Query<RoutingReference>().AsNoTracking().Where(x=>x.TenantId==tenant&&(generation==null||x.GenerationId==generation)&&x.CompanyId==company&&x.Owner=="Purchasing"&&x.Kind=="Supplier"&&supplierIds.Contains(x.SourceId)).Take(101).ToListAsync(ct);
  RoutingReference? partRow=null;PartChangedV1? part=null;
  if(request.PartId.HasValue){partRow=await store.Query<RoutingReference>().AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==tenant&&(generation==null||x.GenerationId==generation)&&x.CompanyId==company&&x.Owner=="Items"&&x.Kind=="Part"&&x.SourceId==request.PartId,ct);part=Decode<PartChangedV1>(partRow);}
  var uomIds=selected.Where(x=>request.Kind=="SupplierService").Select(x=>Decode<SupplierServiceReferenceChangedV1>(x)?.ServiceUomId??Guid.Empty).Distinct().ToArray();
  var uoms=await store.Query<RoutingReference>().AsNoTracking().Where(x=>x.TenantId==tenant&&(generation==null||x.GenerationId==generation)&&(x.CompanyId==company||x.CompanyId==Guid.Empty)&&x.Owner=="Inventory"&&x.Kind=="Uom"&&uomIds.Contains(x.SourceId)).ToListAsync(ct);
  var result=selected.Select(row=>Option(row,request,companyRow,companySnapshot,suppliers,partRow,part,uoms)).ToList();
  if(explicitIds)
  {
   foreach(var id in request.Ids!.Distinct().Where(id=>result.All(x=>x.Id!=id)))result.Add(new(id,request.Kind,null,null,0,null,false,false,null,new("Unknown",0,null),false,["ReferenceNotObserved"]));
   result=result.OrderBy(x=>x.Code??"\uffff",StringComparer.Ordinal).ThenBy(x=>x.Id).ToList();
   // Explicit hydration/selection preserves every requested identity, including inactive and missing rows.
   return new(result,1,Math.Max(1,request.Ids!.Distinct().Count()),false);
  }
  return Api.Page(result,page,size);
 }
 private static T? Decode<T>(RoutingReference? row)where T:class
 {
  if(row==null||row.SourceVersion<=0)return null;
  try{return JsonSerializer.Deserialize<T>(row.Json);}catch(JsonException){return null;}
 }
 private static ReferenceState State(RoutingReference row)=>new(row.SourceVersion>0&&row.ObservedAt!=default?"Observed":"Unknown",row.SourceVersion,row.ObservedAt==default?null:row.ObservedAt);
 private static RoutingReferenceOptionDto Option(RoutingReference row,RoutingReferenceOptionsRequest request,RoutingReference? companyRow,ScopeReferenceChangedV1? company,IReadOnlyList<RoutingReference> suppliers,RoutingReference? partRow,PartChangedV1? part,IReadOnlyList<RoutingReference> uoms)
 {
  var reasons=new List<string>();
  if(row.SourceVersion<=0||row.ObservedAt==default)reasons.Add("SourceEvidenceUnknown");
  if(!row.IsActive)reasons.Add("InactiveReference");
  if(request.Kind=="Supplier")
  {
   var supplier=Decode<SupplierReferenceChangedV1>(row);if(supplier==null)reasons.Add("SupplierSnapshotUnknown");
   else{if(supplier.Id!=row.SourceId||supplier.Version!=row.SourceVersion)reasons.Add("SnapshotVersionMismatch");if(supplier.TenantId!=row.TenantId||supplier.CompanyId!=row.CompanyId)reasons.Add("SnapshotScopeMismatch");if(!supplier.IsActive||supplier.IsDeleted)reasons.Add("SupplierInactiveOrDeleted");if(supplier.Status!="Approved")reasons.Add("SupplierNotApproved");if(request.SupplierId.HasValue&&request.SupplierId!=supplier.Id)reasons.Add("SupplierFilterMismatch");}
   return new(row.SourceId,row.Kind,row.Code,row.Name,row.SourceVersion,row.ObservedAt,row.IsActive,supplier?.IsDeleted??false,supplier?.Status,State(row),reasons.Count==0,reasons.Distinct().ToArray());
  }
  var service=Decode<SupplierServiceReferenceChangedV1>(row);if(service==null){reasons.Add("ServiceSnapshotUnknown");return new(row.SourceId,row.Kind,row.Code,row.Name,row.SourceVersion,row.ObservedAt,row.IsActive,false,null,State(row),false,reasons);}
  if(service.Id!=row.SourceId||service.Version!=row.SourceVersion)reasons.Add("SnapshotVersionMismatch");if(service.TenantId!=row.TenantId||service.CompanyId!=row.CompanyId)reasons.Add("SnapshotScopeMismatch");
  if(!service.IsActive||service.IsDeleted)reasons.Add("ServiceInactiveOrDeleted");if(service.Status!="Approved")reasons.Add("ServiceNotApproved");
  if(service.ServiceType!=SupplierServiceType.SubcontractOperation||service.PricingBasis!="UnitService"||service.UnitPrice<0)reasons.Add("UnsupportedServiceQuote");
  if(request.SupplierId.HasValue&&request.SupplierId!=service.SupplierId)reasons.Add("SupplierFilterMismatch");
  var supplierRow=suppliers.SingleOrDefault(x=>x.SourceId==service.SupplierId);var supplierSnapshot=Decode<SupplierReferenceChangedV1>(supplierRow);
  if(supplierRow==null||supplierSnapshot==null)reasons.Add("SupplierNotObserved");else if(!supplierRow.IsActive||!supplierSnapshot.IsActive||supplierSnapshot.IsDeleted||supplierSnapshot.Status!="Approved")reasons.Add("SupplierNotApproved");else if(supplierSnapshot.Id!=supplierRow.SourceId||supplierSnapshot.Version!=supplierRow.SourceVersion)reasons.Add("SupplierEvidenceMismatch");
  if(companyRow==null||!companyRow.IsActive||company==null||!company.IsActive||company.IsDeleted||company.CurrencyId is null||company.CurrencyId==Guid.Empty)reasons.Add("CompanyCurrencyUnknown");else if(service.CurrencyId!=company.CurrencyId)reasons.Add("CurrencyMismatch");
  if(!uoms.Any(x=>x.SourceId==service.ServiceUomId&&x.IsActive&&x.SourceVersion>0))reasons.Add("ServiceUomNotObservedOrInactive");
  if(!request.PartId.HasValue)reasons.Add("PartContextRequired");else if(partRow==null||!partRow.IsActive||part==null||!part.IsActive||part.SetupStatus is not("Draft" or "Active")||part.ItemType is not("Manufactured" or "Subcontract")||part.LifecycleStatus is "OnHold" or "Discontinued")reasons.Add("PartNotEligible");else if(part.BaseUomId!=service.ServiceUomId)reasons.Add("PartBaseUomMismatch");
  if(!request.EffectiveDate.HasValue)reasons.Add("EffectiveDateRequired");else if(service.EffectiveFrom==default||service.EffectiveFrom>request.EffectiveDate||service.EffectiveTo<=request.EffectiveDate||service.EffectiveTo<=service.EffectiveFrom)reasons.Add("QuoteNotEffective");
  return new(row.SourceId,row.Kind,row.Code,row.Name,row.SourceVersion,row.ObservedAt,row.IsActive,service.IsDeleted,service.Status,State(row),reasons.Count==0,reasons.Distinct().ToArray(),service.SupplierId,supplierRow?.SourceVersion,service.CurrencyId,service.ServiceUomId,service.UnitPrice,service.PricingBasis,service.EffectiveFrom,service.EffectiveTo);
 }
}
public sealed class RoutingReferenceOptionsEndpoint(IModuleStore<RoutingModule> store,IRequestScope scope,IProjectionExecutionContext? projectionContext=null):Endpoint<RoutingReferenceOptionsRequest,PageResult<RoutingReferenceOptionDto>>
{
 public override void Configure()=>Get("/api/v1/manufacturing/routings/references/options");
 public override async Task HandleAsync(RoutingReferenceOptionsRequest request,CancellationToken ct)=>await Send.OkAsync(await RoutingReferenceOptions.ReadAsync(store,scope,request,false,ct,projectionContext),ct);
}
public sealed class RoutingReferenceHydrateEndpoint(IModuleStore<RoutingModule> store,IRequestScope scope,IProjectionExecutionContext? projectionContext=null):Endpoint<RoutingReferenceOptionsRequest,PageResult<RoutingReferenceOptionDto>>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/references/hydrate");
 public override async Task HandleAsync(RoutingReferenceOptionsRequest request,CancellationToken ct)=>await Send.OkAsync(await RoutingReferenceOptions.ReadAsync(store,scope,request,true,ct,projectionContext),ct);
}
