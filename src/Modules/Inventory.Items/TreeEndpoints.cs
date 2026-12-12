using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed class TreeRequest { public Guid? ParentId { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public bool IncludeInactive { get; set; } }
public sealed class GroupTreeEndpoint(PartSetupService service):Endpoint<TreeRequest,PageResult<CatalogDto>>
{
    public override void Configure()=>Get("/api/v1/inventory/item-groups/tree");
    public override Task HandleAsync(TreeRequest request,CancellationToken ct)=>Send.OkAsync(service.GroupTree(request.ParentId,new(){Page=request.Page,PageSize=request.PageSize,IncludeInactive=request.IncludeInactive}),ct);
}
public sealed class GroupDescendantsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<CatalogDto>>
{
    public override void Configure()=>Get("/api/v1/inventory/item-groups/{id:guid}/descendants");
    public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.GroupDescendants(Route<Guid>("id"),request),ct);
}
