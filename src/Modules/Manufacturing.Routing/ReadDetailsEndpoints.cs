using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing;
public sealed class DetailRequest {public Guid Id{get;set;}public Guid? OperationId{get;set;}public Guid? RequirementId{get;set;}}
public sealed class RoutingDetails(RoutingService service,IRequestScope scope):Endpoint<DetailRequest,object>
{
 public override void Configure()=>Get("/api/v1/manufacturing/routings/{Id}/operations","/api/v1/manufacturing/routings/{Id}/operations/{OperationId}","/api/v1/manufacturing/routings/{Id}/operations/{OperationId}/requirements","/api/v1/manufacturing/routings/{Id}/operations/{OperationId}/requirements/{RequirementId}");
 public override async Task HandleAsync(DetailRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.read");var dto=await service.GetAsync(r.Id,ct);Api.SetEtag(HttpContext,dto.Version);if(!r.OperationId.HasValue){await Send.OkAsync(dto.Operations,ct);return;}var o=dto.Operations.SingleOrDefault(x=>x.Id==r.OperationId)??throw new ApiException(404,"NotFound","Operation not found.");if(HttpContext.Request.Path.Value!.Contains("/requirements")){if(r.RequirementId.HasValue)await Send.OkAsync(o.Requirements.SingleOrDefault(x=>x.Id==r.RequirementId)??throw new ApiException(404,"NotFound","Requirement not found."),ct);else await Send.OkAsync(o.Requirements,ct);}else await Send.OkAsync(o,ct);}
}
public sealed class RoutingVersions(RoutingService service,IRequestScope scope):Endpoint<RoutingId,object>
{
 public override void Configure()=>Get("/api/v1/manufacturing/routings/{Id}/versions");
 public override async Task HandleAsync(RoutingId r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.read");var row=await service.Load(r.Id,ct);var versions=await service.Headers.Where(x=>x.RoutingFamilyId==row.RoutingFamilyId).OrderBy(x=>x.RoutingVersion).ThenBy(x=>x.Id).Select(x=>new{x.Id,x.RoutingFamilyId,x.Code,x.RoutingVersion,x.Version,x.Status,x.IsActive}).Take(101).ToArrayAsync(ct);await Send.OkAsync(new{Versions=versions.Take(100),HasMore=versions.Length>100},ct);}
}
public sealed class RoutingDelete(RoutingService service,IRequestScope scope):Endpoint<RoutingId,RoutingDto>
{
 public override void Configure()=>Delete("/api/v1/manufacturing/routings/{Id}");
 public override async Task HandleAsync(RoutingId r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.routing.archive");var dto=await service.ArchiveAsync(r.Id,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
