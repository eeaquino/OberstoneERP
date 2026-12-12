using System.Text.Json;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed partial class EngineeringSetupService
{
 public Task<object> Bootstrap(Guid? afterId,int requestedSize,CancellationToken ct)=>store.WriteAsync<object>(async token=>
 {
  Api.RequirePermission(scope,"manufacturing.engineering.bootstrap");var size=Api.PageSize(requestedSize);var query=Rows<ManufacturingMethodVersion>();if(afterId.HasValue)query=query.Where(x=>x.Id.CompareTo(afterId.Value)>0);var rows=query.OrderBy(x=>x.Id).Take(size+1).ToArray();foreach(var row in rows.Take(size))
  {
   if(row.ReleaseSnapshotJson!=null){var snapshot=JsonSerializer.Deserialize<ManufacturingMethodReleasedV1>(row.ReleaseSnapshotJson)!;await store.PublishAsync(snapshot with{EventId=Guid.CreateVersion7(),Timestamp=DateTimeOffset.UtcNow},token);}
   await Readiness(row,null,token);if(row.Status=="Obsolete")await store.PublishAsync(new ManufacturingMethodObsoletedV1{TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.Version,PartId=row.PartId,RevisionId=row.RevisionId,Reason="Bootstrap historical tombstone"},token);
  }
  return new{Count=Math.Min(rows.Length,size),HasMore=rows.Length>size,NextAfterId=rows.Take(size).LastOrDefault()?.Id,ProjectionCutover="Start delta consumer before snapshot replay; preserve per-kind per-record source versions. Use new/rebuilt consumer effect receipts."};
 },ct);
}
public sealed class EngineeringBootstrapRequest {public Guid? AfterId {get;set;}public int PageSize {get;set;}=25;}
public sealed class EngineeringBootstrapEndpoint(EngineeringSetupService service):FastEndpoints.Endpoint<EngineeringBootstrapRequest,object>
{public override void Configure()=>Post("/api/v1/manufacturing-engineering/bootstrap");public override async Task HandleAsync(EngineeringBootstrapRequest r,CancellationToken ct)=>await Send.OkAsync(await service.Bootstrap(r.AfterId,r.PageSize,ct),ct);}
