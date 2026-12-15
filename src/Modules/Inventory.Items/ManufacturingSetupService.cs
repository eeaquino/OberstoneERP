using System.Text.Json;
using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed record MethodReferenceDto(Guid Id,Guid PartId,Guid? RevisionId,Guid? SiteId,string Code,bool HasReleasedSnapshot,bool IsRetired,bool IsReady,bool IsDefault,DateOnly EffectiveFrom,DateOnly? EffectiveTo,decimal MinimumQuantity,decimal? MaximumQuantity,ReferenceState ReleaseState,ReferenceState ReadinessState,ReferenceState RetirementState,long PartSourceVersion,long RevisionSourceVersion,string IssueCodes,Guid OutputUomId,decimal OutputBaseQuantity,decimal OutputToPartBaseFactor);
public sealed partial class PartSetupService
{
    internal IQueryable<ItemMethodReference> Methods(Guid partId)=>store.Query<ItemMethodReference>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.PartId==partId);
    private bool MethodReady(ItemMethodReference method,Item part,Guid? revisionId,long revisionVersion)
    {
        if(!method.HasReleasedSnapshot||method.IsRetired||!method.IsReady||method.ReleaseSourceVersion<=0||method.ReadinessSourceVersion<method.ReleaseSourceVersion||method.ReleasedPartSourceVersion<=0||(revisionId.HasValue&&method.ReleasedRevisionSourceVersion<=0)||method.ReadyPartSourceVersion<method.ReleasedPartSourceVersion||method.ReadyRevisionSourceVersion<method.ReleasedRevisionSourceVersion||method.ReadyPartSourceVersion!=part.Version||method.ReadyRevisionSourceVersion!=revisionVersion||method.RevisionId!=revisionId||method.MethodId==Guid.Empty||method.BomVersionId==Guid.Empty||method.BomSourceVersion<=0||!method.RoutingVersionId.HasValue||method.RoutingVersionId==Guid.Empty||method.RoutingSourceVersion<=0)return false;
        if(method.OutputUomId==Guid.Empty||method.OutputUomId!=part.BaseUomId||method.OutputBaseQuantity<=0||method.OutputToPartBaseFactor!=1m)return false;
        if(part.SerialTracking!=SerialTrackingLevel.None&&decimal.Truncate(method.OutputBaseQuantity)!=method.OutputBaseQuantity)return false;
        var outputUom=References.SingleOrDefault(x=>x.Kind=="Uom"&&x.Id==method.OutputUomId);if(outputUom==null||!outputUom.IsActive||outputUom.SourceVersion<=0)return false;
        var evidence=JsonSerializer.Deserialize<EvidenceV1[]>(method.ReadinessEvidenceJson)??[];
        bool Observed(string kind,Guid id,long version)=>evidence.Any(x=>x.Kind==kind&&x.Id==id&&x.ObservedVersion==version&&x.ExpectedVersion>0&&x.ObservedVersion>=x.ExpectedVersion&&x.ObservedAt.HasValue);
        return Observed("Part",part.Id,part.Version)&&Observed("Uom",method.OutputUomId,outputUom.SourceVersion)&&Observed("Bom",method.BomVersionId,method.BomSourceVersion)&&Observed("Routing",method.RoutingVersionId!.Value,method.RoutingSourceVersion)&&(!revisionId.HasValue||Observed("Revision",revisionId.Value,revisionVersion));
    }
    private void MethodIssues(List<ValidationIssue> issues,Item part,Guid? revisionId,long revisionVersion,DateOnly date,Guid? siteId,decimal? requestedQuantity=null)
    {
        var quantity=requestedQuantity??(part.MinimumOrderQuantity is >0?part.MinimumOrderQuantity.Value:1m);
        var candidates=Methods(part.Id).Where(x=>x.HasReleasedSnapshot&&!x.IsRetired&&x.IsDefault&&x.ProductionPolicy=="Manufactured"&&x.RevisionId==revisionId&&x.EffectiveFrom<=date&&(!x.EffectiveTo.HasValue||x.EffectiveTo>date)&&x.MinimumQuantity<=quantity&&(!x.MaximumQuantity.HasValue||x.MaximumQuantity>quantity));
        var siteSpecific=siteId.HasValue?candidates.Where(x=>x.SiteId==siteId).Take(2).ToList():[];
        var matches=siteSpecific.Count>0?siteSpecific:candidates.Where(x=>x.SiteId==null).Take(2).ToList();
        var field=siteId.HasValue?$"manufacturingMethods[{siteId}]":"manufacturingMethods";
        if(matches.Count==0)issues.Add(new(field,"ReferenceNotReady","An applicable released default manufacturing method has not been observed."));
        else if(matches.Count>1)issues.Add(new(field,"AmbiguousMethod","Multiple equally specific released default methods match date/site/activation quantity."));
        else if(matches[0].OutputUomId==Guid.Empty||matches[0].OutputToPartBaseFactor==0||matches[0].OutputBaseQuantity==0)issues.Add(new(field+".outputUomId","ReferenceNotReady","Validated canonical output facts are unknown; old release messages do not imply factor 1."));
        else if(matches[0].OutputUomId!=part.BaseUomId||matches[0].OutputToPartBaseFactor!=1m)issues.Add(new(field+".outputUomId","IncompatibleOutputUom","Released method output must be explicitly canonical part-base UOM; inferred conversions are unavailable."));
        else if(matches[0].OutputBaseQuantity<=0)issues.Add(new(field+".outputBaseQuantity","PositiveRequired","Released output quantity must be positive."));
        else if(part.SerialTracking!=SerialTrackingLevel.None&&decimal.Truncate(matches[0].OutputBaseQuantity)!=matches[0].OutputBaseQuantity)issues.Add(new(field+".outputBaseQuantity","IntegralRequired","Serial-controlled manufactured output must be integral."));
        else if(!MethodReady(matches[0],part,revisionId,revisionVersion))issues.Add(new(field,"ReferenceNotReady","Released method requires current exact part/revision and BOM/routing readiness evidence; an unknown, obsolete or draft alternative cannot satisfy this gate."));
    }
    internal IReadOnlyList<ValidationIssue> ManufacturingIssues(Item part,ItemRevision? releaseRevision=null,DateOnly? requestedDate=null,decimal? requestedQuantity=null,Guid? requestedSite=null)
    {
        var issues=new List<ValidationIssue>();Guid? revisionId=releaseRevision?.Id;long revisionVersion=releaseRevision?.Version??0;var date=releaseRevision?.EffectiveFrom??requestedDate??DateOnly.FromDateTime(DateTime.UtcNow);
        if(releaseRevision==null&&part.RevisionControl!=RevisionControlMode.None)
        {
            var revisions=Revisions(part.Id).Where(x=>x.Status==RevisionStatus.Released&&x.IsDefault&&x.EffectiveFrom.HasValue&&x.EffectiveFrom<=date&&(!x.EffectiveTo.HasValue||x.EffectiveTo>date)).Take(2).ToList();
            if(revisions.Count!=1){issues.Add(new("revisionControl",revisions.Count==0?"ReferenceNotReady":"AmbiguousRevision","Exactly one effective released default revision is required for this revision policy."));return issues;}
            revisionId=revisions[0].Id;revisionVersion=revisions[0].Version;
        }
        var sites=Scoped<ItemSite>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.IsActive&&x.IsManufacturable).Select(x=>x.SiteId).Distinct().ToList();
        if(sites.Count==0)
        {
            if(releaseRevision==null)issues.Add(new("sites","Required","Manufactured activation requires an enabled manufacturable site."));
            else MethodIssues(issues,part,revisionId,revisionVersion,date,null);
        }
        else foreach(var site in sites)MethodIssues(issues,part,revisionId,revisionVersion,date,site,requestedQuantity);
        if(requestedSite.HasValue&&!sites.Contains(requestedSite.Value))issues.Add(new("siteId","IncompatibleReference","Requested activation site must be an enabled manufacturable part-site; activation still validates every enabled manufacturing site."));
        return issues;
    }
    public PageResult<MethodReferenceDto> ManufacturingEvidence(Guid partId,ListRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");Part(partId);var q=Methods(partId);if(body.Ids!=null){var ids=ParseIds(body.Ids);q=q.Where(x=>ids.Contains(x.Id));}if(body.Search!=null)q=q.Where(x=>x.Code.Contains(body.Search));var size=Api.PageSize(body.PageSize);var page=Api.PageNumber(body.Page);var rows=q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();
        return new(rows.Take(size).Select(x=>new MethodReferenceDto(x.Id,x.PartId,x.RevisionId,x.SiteId,x.Code,x.HasReleasedSnapshot,x.IsRetired,x.IsReady,x.IsDefault,x.EffectiveFrom,x.EffectiveTo,x.MinimumQuantity,x.MaximumQuantity,new(x.HasReleasedSnapshot?"Released":"Unknown",x.ReleaseSourceVersion,x.ReleaseObservedAt),new(x.IsReady?"ObservedReady":"NotReady",x.ReadinessSourceVersion,x.ReadinessObservedAt),new(x.IsRetired?"Obsolete":"NotObserved",x.RetirementSourceVersion,x.RetirementObservedAt),x.ReadyPartSourceVersion,x.ReadyRevisionSourceVersion,x.IssueCodes,x.OutputUomId,x.OutputBaseQuantity,x.OutputToPartBaseFactor)).ToList(),page,size,rows.Count>size);
    }
}
public sealed class ManufacturingEvidenceEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<MethodReferenceDto>>
{
    public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/manufacturing-evidence");
    public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.ManufacturingEvidence(Route<Guid>("partId"),request),ct);
}
