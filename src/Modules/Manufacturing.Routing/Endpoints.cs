using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing;
public class RoutingSearch {public Guid Id {get;set;}public string? Search {get;set;}public int Page {get;set;}=1;public int PageSize {get;set;}=25;public Guid[]? Ids {get;set;}public bool IncludeInactive {get;set;}public Guid? PartId {get;set;}public Guid? RevisionId {get;set;}public Guid? SiteId {get;set;}}
public sealed class RoutingRead(RoutingService service,IRequestScope scope):Endpoint<RoutingSearch,object>
{
 public override void Configure()=>Get("/api/v1/manufacturing/routings","/api/v1/manufacturing/routings/options","/api/v1/manufacturing/routings/hydrate","/api/v1/manufacturing/routings/{Id}");
 public override async Task HandleAsync(RoutingSearch r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.read");if(r.Id!=Guid.Empty){var dto=await service.GetAsync(r.Id,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);return;}if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs.");var q=service.Headers;if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));if(r.PartId.HasValue)q=q.Where(x=>x.ItemId==r.PartId);if(r.RevisionId.HasValue)q=q.Where(x=>x.RevisionId==r.RevisionId);if(r.SiteId.HasValue)q=q.Where(x=>x.SiteId==r.SiteId);var ids=await q.OrderBy(x=>x.Code).ThenBy(x=>x.RoutingVersion).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).Select(x=>x.Id).ToArrayAsync(ct);var rows=new List<RoutingDto>();foreach(var id in ids)rows.Add(await service.GetAsync(id,ct));await Send.OkAsync(Api.Page(rows,r.Page,r.PageSize),ct);}
}
public sealed class RoutingMetadata(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure()=>Get("/api/v1/manufacturing/routings/metadata");
 public override async Task HandleAsync(CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.read");await Send.OkAsync(new{Statuses=new[]{"Draft","Active","Archived"},VersionConcurrency="Strong If-Match required; operation commands use header ETag.",Selection="Exactly one direct resource or capability; exact part/revision/site.",Features=new{SubcontractDefinitionQuotes=true,OutsideProcessingExecution=false,ApprovedEcoV2ReleaseArchive=true,FiniteScheduling=false},ReferenceSelectors=new{Options="GET /api/v1/manufacturing/routings/references/options",Hydrate="POST /api/v1/manufacturing/routings/references/hydrate",Kinds=new[]{"Supplier","SupplierService"},MaxIds=100,ServiceSelectionContext="PartId and EffectiveDate required for full local quote selectability; polling may omit context and inspect actual SourceVersion/Status.",Freshness="Current Routing-owned projected evidence; not authoritative cross-owner lookup or release guarantee."},Unsupported=new[]{"Subcontract supports approved exact-version UnitService definition quotes only; no dispatch, receipt, currency conversion or inferred UOM conversion.","Timing preview is nominal serial duration, not finite scheduling.","Crew sizes above one block release until aggregate labor availability is owner-evidenced.","Operation master values are evidence only; author materialized operation values explicitly."}},ct);}
}
public sealed class HeaderRequest:HeaderInput {public Guid Id {get;set;}}
public sealed class RoutingCreate(RoutingService service,IRequestScope scope):Endpoint<HeaderRequest,RoutingDto>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings");
 public override async Task HandleAsync(HeaderRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.create");var dto=await service.CreateAsync(r,ct);Api.SetEtag(HttpContext,dto.Version);HttpContext.Response.Headers.Location=$"/api/v1/manufacturing/routings/{dto.Id}";await Send.ResponseAsync(dto,201,ct);}
}
public sealed class RoutingUpdate(RoutingService service,IRequestScope scope):Endpoint<HeaderRequest,RoutingDto>
{
 public override void Configure()=>Put("/api/v1/manufacturing/routings/{Id}");
 public override async Task HandleAsync(HeaderRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.update");var dto=await service.UpdateAsync(r.Id,r,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
public sealed class CloneRequest {public Guid Id {get;set;}public string RoutingVersion {get;set;}="";}
public sealed class RoutingClone(RoutingService service,IRequestScope scope):Endpoint<CloneRequest,RoutingDto>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/{Id}/clone","/api/v1/manufacturing/routings/{Id}/versions");
 public override async Task HandleAsync(CloneRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.create");var dto=await service.CloneAsync(r.Id,r.RoutingVersion,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);HttpContext.Response.Headers.Location=$"/api/v1/manufacturing/routings/{dto.Id}";await Send.ResponseAsync(dto,201,ct);}
}
public sealed class OperationRequest:OperationInput {public Guid Id {get;set;}public Guid? OperationId {get;set;}}
public sealed class RoutingOperationWrite(RoutingService service,IRequestScope scope):Endpoint<OperationRequest,RoutingDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/manufacturing/routings/{Id}/operations","/api/v1/manufacturing/routings/{Id}/operations/{OperationId}");}
 public override async Task HandleAsync(OperationRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.update");var method=HttpContext.Request.Method;if((method=="POST"&&r.OperationId.HasValue)||(method!="POST"&&!r.OperationId.HasValue))throw new ApiException(405,"InvalidOperationRoute","POST collection or PUT/DELETE operation ID.");var dto=await service.OperationAsync(r.Id,r.OperationId,r,method=="DELETE",HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.ResponseAsync(dto,method=="POST"?201:200,ct);}
}
public sealed class RequirementRequest:RequirementInput {public Guid Id {get;set;}public Guid OperationId {get;set;}public Guid? RequirementId {get;set;}}
public sealed class RoutingRequirementWrite(RoutingService service,IRequestScope scope):Endpoint<RequirementRequest,RoutingDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/manufacturing/routings/{Id}/operations/{OperationId}/requirements","/api/v1/manufacturing/routings/{Id}/operations/{OperationId}/requirements/{RequirementId}");}
 public override async Task HandleAsync(RequirementRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.update");var method=HttpContext.Request.Method;if((method=="POST"&&r.RequirementId.HasValue)||(method!="POST"&&!r.RequirementId.HasValue))throw new ApiException(405,"InvalidRequirementRoute","POST collection or PUT/DELETE requirement ID.");var dto=await service.RequirementAsync(r.Id,r.OperationId,r.RequirementId,r,method=="DELETE",HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.ResponseAsync(dto,method=="POST"?201:200,ct);}
}
public sealed class ReorderRequest {public Guid Id {get;set;}public Guid[] OperationIds {get;set;}=[];}
public sealed class RoutingReorder(RoutingService service,IRequestScope scope):Endpoint<ReorderRequest,RoutingDto>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/{Id}/operations/reorder");
 public override async Task HandleAsync(ReorderRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.update");var dto=await service.ReorderAsync(r.Id,r.OperationIds,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
public sealed class RoutingId {public Guid Id {get;set;}}
public sealed class RoutingValidate(RoutingService service,IRequestScope scope):Endpoint<RoutingId,ValidationResult>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/{Id}/validate");
 public override async Task HandleAsync(RoutingId r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.read");await Send.OkAsync(await service.ValidateAsync(r.Id,ct),ct);}
}
public sealed class RoutingRelease(RoutingService service,IRequestScope scope):Endpoint<RoutingId,RoutingDto>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/{Id}/release");
 public override async Task HandleAsync(RoutingId r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.release");var dto=await service.ReleaseAsync(r.Id,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
public sealed class RoutingArchive(RoutingService service,IRequestScope scope):Endpoint<RoutingId,RoutingDto>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/{Id}/archive");
 public override async Task HandleAsync(RoutingId r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.archive");var dto=await service.ArchiveAsync(r.Id,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
public sealed class TimingRequest {public Guid Id {get;set;}public decimal Quantity {get;set;}}
public sealed class RoutingTiming(RoutingService service,IRequestScope scope):Endpoint<TimingRequest,object>
{
 public override void Configure()=>Post("/api/v1/manufacturing/routings/{Id}/timing-preview");
 public override async Task HandleAsync(TimingRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.read");await Send.OkAsync(await service.TimingAsync(r.Id,r.Quantity,ct),ct);}
}
