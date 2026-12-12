using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed record MethodOptionDto(Guid Id,Guid MethodId,string Code,string Name,string VersionCode,long SourceVersion,Guid PartId,Guid? RevisionId,Guid? SiteId,DateOnly EffectiveFrom,DateOnly? EffectiveTo,decimal MinimumQuantity,decimal? MaximumQuantity,bool IsDefault,string Status,bool IsSelectable,string[] Reasons,EvidenceV1[] Evidence);
public sealed partial class EngineeringSetupService
{
 public PageResult<MethodOptionDto> Options(EngineeringListRequest r)
 {
  var page=List(r.PartId,r.RevisionId,r.SiteId,r.Search,r.Page,r.PageSize,r.Ids,r.IncludeInactive||r.Ids is{Length:>0});var methodIds=page.Items.Select(x=>x.MethodId).Distinct().ToArray();var families=Rows<ManufacturingMethod>().Where(x=>methodIds.Contains(x.Id)).ToDictionary(x=>x.Id);return new(page.Items.Select(x=>{var family=families[x.MethodId];var reasons=x.Readiness.Issues.Select(i=>i.Code).ToList();if(x.Status!="Released")reasons.Add("MethodNotReleased");if(x.Definition.RevisionId.HasValue){var reference=References().SingleOrDefault(p=>p.Id==x.Definition.RevisionId);if(reference==null||System.Text.Json.JsonSerializer.Deserialize<OberstoneERP.Modules.Inventory.Items.Contracts.RevisionReferenceChangedV1>(reference.SnapshotJson)?.Status!="Released")reasons.Add("RevisionNotOperational");}return new MethodOptionDto(x.Id,x.MethodId,family.Code,family.Name,x.VersionCode,x.Version,x.Definition.PartId,x.Definition.RevisionId,x.Definition.SiteId,x.Definition.EffectiveFrom,x.Definition.EffectiveTo,x.Definition.MinimumQuantity,x.Definition.MaximumQuantity,x.Definition.IsDefault,x.Status,reasons.Count==0,reasons.Distinct().ToArray(),x.Evidence);}).ToArray(),page.Page,page.PageSize,page.HasMore);
 }
}
public sealed class EngineeringMethodOptionsEndpoint(EngineeringSetupService service):Endpoint<EngineeringListRequest,PageResult<MethodOptionDto>>
{public override void Configure()=>Get("/api/v1/manufacturing-methods/options","/api/v1/manufacturing-methods/by-ids");public override async Task HandleAsync(EngineeringListRequest r,CancellationToken ct)=>await Send.OkAsync(service.Options(r),ct);}
