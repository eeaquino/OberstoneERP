using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed record MethodFamilyDto(Guid Id,long Version,string Code,string Name,Guid PartId,bool IsActive);
public sealed partial class EngineeringSetupService
{
 public PageResult<MethodFamilyDto> Families(Guid? partId,string? search,int page,int size,Guid[]? ids,bool includeInactive)
 {
  Api.RequirePermission(scope,"manufacturing.engineering.read");page=Math.Max(1,page);size=Api.PageSize(size);if(ids?.Length>100)throw new ApiException(422,"TooManyIds","At most 100 saved IDs.");var query=Rows<ManufacturingMethod>();if(partId.HasValue)query=query.Where(x=>x.PartId==partId);if(!includeInactive&&ids is not{Length:>0})query=query.Where(x=>x.IsActive);if(ids is{Length:>0})query=query.Where(x=>ids.Contains(x.Id));if(!string.IsNullOrWhiteSpace(search))query=query.Where(x=>x.Code.Contains(search)||x.Name.Contains(search));var rows=query.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip((page-1)*size).Take(size+1).ToArray();return new(rows.Take(size).Select(x=>new MethodFamilyDto(x.Id,x.Version,x.Code,x.Name,x.PartId,x.IsActive)).ToArray(),page,size,rows.Length>size);
 }
 public Task<MethodFamilyDto> RenameFamily(Guid id,string name,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>{Api.RequirePermission(scope,"manufacturing.engineering.write");var row=Find<ManufacturingMethod>(id);Api.RequireVersion(context,row.Version);if(string.IsNullOrWhiteSpace(name)||name.Length>200)throw new ApiException(422,"InvalidName","A name of at most 200 characters is required.");row.Name=name.Trim();Api.Changed(row,scope);await store.SaveChangesAsync(token);return new MethodFamilyDto(row.Id,row.Version,row.Code,row.Name,row.PartId,row.IsActive);},ct);
}
public sealed class EngineeringFamiliesEndpoint(EngineeringSetupService service):FastEndpoints.Endpoint<EngineeringListRequest,PageResult<MethodFamilyDto>>
{public override void Configure()=>Get("/api/v1/manufacturing-methods");public override async Task HandleAsync(EngineeringListRequest r,CancellationToken ct)=>await Send.OkAsync(service.Families(r.PartId,r.Search,r.Page,r.PageSize,r.Ids,r.IncludeInactive),ct);}
public sealed class EngineeringFamilyUpdateRequest {public Guid Id {get;set;}public string Name {get;set;}="";}
public sealed class EngineeringFamilyUpdateEndpoint(EngineeringSetupService service):FastEndpoints.Endpoint<EngineeringFamilyUpdateRequest,MethodFamilyDto>
{public override void Configure()=>Put("/api/v1/manufacturing-methods/{id}");public override async Task HandleAsync(EngineeringFamilyUpdateRequest r,CancellationToken ct){var row=await service.RenameFamily(r.Id,r.Name,HttpContext,ct);Api.SetEtag(HttpContext,row.Version);await Send.OkAsync(row,ct);}}
