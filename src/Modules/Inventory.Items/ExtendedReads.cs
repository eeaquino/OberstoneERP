using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed record AuditDto(Guid Id,long Version,DateTime CreatedAt,Guid CreatedBy,DateTime? ModifiedAt,Guid? ModifiedBy);
public sealed record RevisionHistoryDto(Guid Id,Guid RevisionId,string FromStatus,string ToStatus,string? Reason,Guid ActorId,DateTimeOffset At);
public sealed record RevisionDifferenceDto(string Field,string? Left,string? Right);
public sealed class DifferenceRequest { public Guid LeftId { get; set; } public Guid RightId { get; set; } }
public sealed partial class PartSetupService
{
    public AuditDto Audit(Guid id){Api.RequirePermission(scope,"Inventory.Items.Read");var p=Part(id);return new(p.Id,p.Version,p.CreatedAt,p.CreatedBy,p.ModifiedAt,p.ModifiedBy);}
    public PageResult<RevisionHistoryDto> RevisionHistory(Guid partId,Guid revisionId,ListRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");Revision(partId,revisionId);var size=Api.PageSize(body.PageSize);var page=Api.PageNumber(body.Page);var rows=store.Query<RevisionTransition>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.RevisionId==revisionId).OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(x=>new RevisionHistoryDto(x.Id,x.RevisionId,x.FromStatus,x.ToStatus,x.Reason,x.CreatedBy,x.CreatedAt)).ToList(),page,size,rows.Count>size);
    }
    public IReadOnlyList<RevisionDifferenceDto> RevisionDifferences(Guid partId,DifferenceRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var l=Revision(partId,body.LeftId);var r=Revision(partId,body.RightId);var result=new List<RevisionDifferenceDto>();void Compare(string field,string? left,string? right){if(left!=right)result.Add(new(field,left,right));}Compare("specification",l.ChangeDescription,r.ChangeDescription);Compare("notes",l.Notes,r.Notes);Compare("effectiveFrom",l.EffectiveFrom?.ToString("yyyy-MM-dd"),r.EffectiveFrom?.ToString("yyyy-MM-dd"));Compare("effectiveTo",l.EffectiveTo?.ToString("yyyy-MM-dd"),r.EffectiveTo?.ToString("yyyy-MM-dd"));Compare("isDefault",l.IsDefault.ToString(),r.IsDefault.ToString());return result;
    }
    public PageResult<PolicyDto> HydratePolicies(Guid partId,bool sites,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required.");return PolicyList(partId,sites,body);}
    public PageResult<BarcodeDto> HydrateBarcodes(Guid partId,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required.");return BarcodeList(partId,body);}
    public PageResult<AlternativeDto> HydrateAlternatives(Guid partId,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required.");return AlternativeList(partId,body);}
    public PageResult<OptionDto> PolicyOptions(Guid partId,bool sites,ListRequest body)
    {
        var page=PolicyList(partId,sites,body);return new(page.Items.Select(x=>{var reference=References.SingleOrDefault(r=>r.Id==x.Stored.ReferenceId&&r.Kind==(sites?"Site":"Warehouse"));return new OptionDto(x.Id,reference?.Code??x.Stored.ReferenceId.ToString(),reference?.Name??"Unresolved reference",x.Version,x.Stored.IsActive&&x.Validation.IsReady,x.Validation.IsReady?null:"ReferenceNotReady");}).ToList(),page.Page,page.PageSize,page.HasMore);
    }
    public PageResult<OptionDto> BarcodeOptions(Guid partId,ListRequest body){var page=BarcodeList(partId,body);return new(page.Items.Select(x=>new OptionDto(x.Id,x.Value.Barcode,x.Value.Description??x.Value.Barcode,x.Version,x.Value.IsActive,x.Value.IsActive?null:"Inactive")).ToList(),page.Page,page.PageSize,page.HasMore);}
    public PageResult<OptionDto> AlternativeOptions(Guid partId,ListRequest body){var page=AlternativeList(partId,body);return new(page.Items.Select(x=>{var p=Part(x.Value.AlternativeItemId);return new OptionDto(x.Id,p.ItemNumber,p.Name,x.Version,x.Value.IsActive&&p.SetupStatus==PartSetupStatus.Active,p.SetupStatus==PartSetupStatus.Active?null:"PartNotActive");}).ToList(),page.Page,page.PageSize,page.HasMore);}
    private Guid[] GroupSubtree(Guid id)
    {
        if(!Groups.Any(x=>x.Id==id))throw new ApiException(404,"GroupNotFound","Group missing.");var visited=new HashSet<Guid>{id};var frontier=new[]{id};var depth=0;
        while(frontier.Length>0)
        {
            if(++depth>256)throw new ApiException(409,"HierarchyTooDeep","Hierarchy traversal exceeded 256 levels.");
            var children=Groups.Where(x=>x.ParentItemGroupId.HasValue&&frontier.Contains(x.ParentItemGroupId.Value)).Select(x=>x.Id).Take(1001-visited.Count).ToList();
            if(children.Count+visited.Count>1000)throw new ApiException(409,"HierarchyTooLarge","Subtree exceeds the 1000-group bounded impact-preview budget.");
            frontier=children.Where(x=>visited.Add(x)).ToArray();
        }
        return visited.ToArray();
    }
    public PageResult<CatalogDto> GroupTree(Guid? parentId,ListRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");if(parentId.HasValue&&!Groups.Any(x=>x.Id==parentId))throw new ApiException(404,"GroupNotFound","Group missing.");var q=Groups.Where(x=>x.ParentItemGroupId==parentId);if(!body.IncludeInactive)q=q.Where(x=>x.IsActive);var size=Api.PageSize(body.PageSize);var page=Api.PageNumber(body.Page);var rows=q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(GroupDto).ToList(),page,size,rows.Count>size);
    }
    public PageResult<CatalogDto> GroupDescendants(Guid id,ListRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var ids=GroupSubtree(id).Where(x=>x!=id).ToArray();var q=Groups.Where(x=>ids.Contains(x.Id));if(!body.IncludeInactive)q=q.Where(x=>x.IsActive);var size=Api.PageSize(body.PageSize);var page=Api.PageNumber(body.Page);var rows=q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(GroupDto).ToList(),page,size,rows.Count>size);
    }
    public PageResult<PartDto> GroupAffected(Guid id,ListRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var ids=GroupSubtree(id);var size=Api.PageSize(body.PageSize);var page=Api.PageNumber(body.Page);var rows=Parts.Where(x=>ids.Contains(x.ItemGroupId)).OrderBy(x=>x.ItemNumber).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(Dto).ToList(),page,size,rows.Count>size);
    }
}
public sealed class PartAuditEndpoint(PartSetupService service):Endpoint<ListRequest,AuditDto>{public override void Configure()=>Get("/api/v1/inventory/parts/{id:guid}/audit");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.Audit(Route<Guid>("id")),ct);}
public sealed class RevisionHistoryEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<RevisionHistoryDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/history");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.RevisionHistory(Route<Guid>("partId"),Route<Guid>("id"),request),ct);}
public sealed class RevisionDifferencesEndpoint(PartSetupService service):Endpoint<DifferenceRequest,IReadOnlyList<RevisionDifferenceDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/revisions/differences");public override Task HandleAsync(DifferenceRequest request,CancellationToken ct)=>Send.OkAsync(service.RevisionDifferences(Route<Guid>("partId"),request),ct);}
public sealed class SitePolicyHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<PolicyDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/sites/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydratePolicies(Route<Guid>("partId"),true,request),ct);}
public sealed class WarehousePolicyHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<PolicyDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/warehouses/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydratePolicies(Route<Guid>("partId"),false,request),ct);}
public sealed class BarcodeHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<BarcodeDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/barcodes/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydrateBarcodes(Route<Guid>("partId"),request),ct);}
public sealed class AlternativeHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<AlternativeDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/alternatives/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydrateAlternatives(Route<Guid>("partId"),request),ct);}
public sealed class SitePolicyOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/sites/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.PolicyOptions(Route<Guid>("partId"),true,request),ct);}
public sealed class WarehousePolicyOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/warehouses/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.PolicyOptions(Route<Guid>("partId"),false,request),ct);}
public sealed class BarcodeOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/barcodes/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.BarcodeOptions(Route<Guid>("partId"),request),ct);}
public sealed class AlternativeOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/alternatives/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.AlternativeOptions(Route<Guid>("partId"),request),ct);}
public sealed class GroupAffectedPartsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<PartDto>>{public override void Configure()=>Get("/api/v1/inventory/item-groups/{id:guid}/affected-parts");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.GroupAffected(Route<Guid>("id"),request),ct);}
