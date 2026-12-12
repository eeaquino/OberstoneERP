using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Controlling;
public sealed class DimensionSearch
{
 public string Resource{get;set;}="";public Guid Id{get;set;}public Guid[]? Ids{get;set;}public string? Search{get;set;}public Guid? SiteId{get;set;}public Guid? ParentId{get;set;}public Guid? CurrencyId{get;set;}public DateOnly? EffectiveDate{get;set;}public bool IncludeInactive{get;set;}public int Page{get;set;}=1;public int PageSize{get;set;}=25;
}
internal static class DimensionRoutes
{
 public static readonly string[] Resources=["cost-centers","profit-centers","internal-orders"];
 public static string[] Paths(params string[] suffixes)=>Resources.SelectMany(r=>suffixes.Select(s=>"/api/v1/finance/"+r+s)).ToArray();
 public static string Resource(Microsoft.AspNetCore.Http.HttpContext context)=>context.Request.Path.Value!.Split('/')[4];
}
public sealed class DimensionRead(DimensionService service,IRequestScope scope):Endpoint<DimensionSearch,object>
{
 public override void Configure()=>Get(DimensionRoutes.Paths("","/options","/hydrate","/{Id:guid}"));
 public override async Task HandleAsync(DimensionSearch r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.dimensions.read");var kind=DimensionService.Kind(DimensionRoutes.Resource(HttpContext));var q=service.Rows(kind);
  if(r.Id!=Guid.Empty){var row=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Dimension not found.");Api.SetEtag(HttpContext,row.Version);await Send.OkAsync(await service.DtoAsync(kind,row,r.EffectiveDate,ct),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 hydration IDs.");var hydrate=r.Ids is {Length:>0};if(HttpContext.Request.Path.Value!.EndsWith("/hydrate")&&!hydrate)throw new ApiException(422,"IdsRequired","Hydration requires between 1 and 100 saved IDs.");
  if(hydrate)q=q.Where(x=>r.Ids!.Contains(x.Id));else{q=q.Where(x=>!x.IsDeleted);if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);}
  if(r.SiteId.HasValue)q=q.Where(x=>x.SiteId==null||x.SiteId==r.SiteId);if(r.ParentId.HasValue)q=q.Where(x=>x.ParentId==r.ParentId);if(r.CurrencyId.HasValue)q=q.Where(x=>x.CurrencyId==r.CurrencyId);
  if(!string.IsNullOrWhiteSpace(r.Search)){var term=r.Search.Trim();q=q.Where(x=>x.Code.Contains(term)||x.Name.Contains(term));}
  var options=HttpContext.Request.Path.Value!.EndsWith("/options");
  if(options&&!hydrate){var date=(r.EffectiveDate??DateOnly.FromDateTime(DateTime.UtcNow)).ToDateTime(TimeOnly.MinValue);q=q.Where(x=>x.IsActive&&!x.IsDeleted&&x.AllowPosting&&(x.From==null||x.From<=date)&&(x.To==null||date<x.To));}
  var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);var dtos=new List<object>();foreach(var row in rows)dtos.Add(await service.DtoAsync(kind,row,r.EffectiveDate,ct));await Send.OkAsync(Api.Page(dtos,r.Page,r.PageSize),ct);
 }
}
public sealed class DimensionWrite(DimensionService service):Endpoint<DimensionWriteRequest,object>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes(DimensionRoutes.Paths("","/{Id:guid}"));}
 public override async Task HandleAsync(DimensionWriteRequest r,CancellationToken ct)
 {
  // A body Id must never override the URL aggregate identity.
  r.Id=HttpContext.Request.RouteValues.TryGetValue("Id",out var raw)&&Guid.TryParse(raw?.ToString(),out var id)?id:Guid.Empty;
  var resource=DimensionRoutes.Resource(HttpContext);var kind=DimensionService.Kind(resource);var method=HttpContext.Request.Method;
  if(method!="POST"&&r.Id==Guid.Empty)throw new ApiException(404,"NotFound","An aggregate route identity is required.");
  if(method=="POST"&&r.Id!=Guid.Empty)throw new ApiException(405,"MethodNotAllowed","Create uses the collection route.");
  var row=await service.WriteAsync(kind,r,method,HttpContext,ct);Api.SetEtag(HttpContext,row.Version);if(method=="POST")HttpContext.Response.Headers.Location=$"/api/v1/finance/{resource}/{row.Id}";await Send.ResponseAsync(await service.DtoAsync(kind,row,null,ct),method=="POST"?201:200,ct);
 }
}
public sealed class DimensionValidate(DimensionService service,IRequestScope scope):Endpoint<DimensionWriteRequest,ValidationResult>
{
 public override void Configure()=>Post(DimensionRoutes.Paths("/validate"));
 public override async Task HandleAsync(DimensionWriteRequest r,CancellationToken ct){Api.RequirePermission(scope,"finance.dimensions.read");await Send.OkAsync(await service.ValidateAsync(DimensionService.Kind(DimensionRoutes.Resource(HttpContext)),r,ct),ct);}
}
public sealed class DimensionMetadata(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure()=>Get(DimensionRoutes.Paths("/metadata"));
 public override async Task HandleAsync(CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.dimensions.read");var resource=DimensionRoutes.Resource(HttpContext);var kind=DimensionService.Kind(resource);
  await Send.OkAsync(new{Kind=kind,Scope="AuthenticatedTenantCompany",RequiredFields=kind=="InternalOrder"?new[]{"Code","Name","CurrencyId"}:new[]{"Code","Name"},FieldLengths=new{Code=50,Name=200,Description=500},OptionalFields=kind=="InternalOrder"?new[]{"Description","SiteId","ResponsibleCostCenterId","SettlementCostCenterId","EffectiveFrom","EffectiveTo"}:new[]{"Description","SiteId","ParentId","EffectiveFrom","EffectiveTo"},Defaults=new{IsActive=true,AllowPosting=true},Effectivity="[EffectiveFrom,EffectiveTo)",Concurrency="Strong If-Match required for PUT and DELETE",Permissions=new{Read="finance.dimensions.read",Create="finance.dimensions.create",Update="finance.dimensions.update",Archive="finance.dimensions.archive",Bootstrap=new[]{"setup.bootstrap","finance.dimensions.read"}},AllowedActions=new{Read=true,Create=scope.HasPermission("finance.dimensions.create"),Update=scope.HasPermission("finance.dimensions.update"),Archive=scope.HasPermission("finance.dimensions.archive"),Bootstrap=scope.HasPermission("setup.bootstrap")},MaximumPageSize=100,MaximumHydrationIds=100,MaximumHierarchyDepth=100,CostCenterTypes=kind=="CostCenter"?Enum.GetNames<Entities.CostCenterType>():null,OrderTypes=kind=="InternalOrder"?Enum.GetNames<Entities.InternalOrderType>():null,MutableFlags=new[]{"IsActive","AllowPosting"},LookupUrls=new{Companies="/api/v1/companies/options",Sites="/api/v1/sites/options",Currencies="/api/v1/currencies/options",Parents=kind=="InternalOrder"?null:$"/api/v1/finance/{resource}/options",CostCenters="/api/v1/finance/cost-centers/options"},Rules=new[]{"Owner evidence required; Unknown is not Ready","Same-owner scoped eligible hierarchy, no cycles","No operational balances writable","Changing SiteId invalidates parent and cost center selections"},UnavailableFeatures=new[]{"Operational cost posting","Budget and actual balance mutations"}},ct);
 }
}
public sealed class DimensionBootstrapRequest {public int Page{get;set;}=1;public int PageSize{get;set;}=100;}
public sealed class DimensionBootstrap(IModuleStore<FinanceControllingModule> store,DimensionService service,IRequestScope scope):Endpoint<DimensionBootstrapRequest,object>
{
 public override void Configure()=>Post(DimensionRoutes.Paths("/reference-bootstrap"));
 public override async Task HandleAsync(DimensionBootstrapRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"setup.bootstrap");Api.RequirePermission(scope,"finance.dimensions.read");var kind=DimensionService.Kind(DimensionRoutes.Resource(HttpContext));
  var result=await store.WriteAsync(async token=>{var rows=await service.Rows(kind).OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(token);foreach(var row in rows.Take(Api.PageSize(r.PageSize)))await service.PublishAsync(kind,row,token);return new{Published=Math.Min(rows.Count,Api.PageSize(r.PageSize)),Page=Api.PageNumber(r.Page),PageSize=Api.PageSize(r.PageSize),HasMore=rows.Count>Api.PageSize(r.PageSize),SourceVersionsPreserved=true,NewEventIds=true,Consistency="Per-record full snapshots; repeat pages plus delta replay during concurrent catalog edits."};},ct);await Send.OkAsync(result,ct);
 }
}
