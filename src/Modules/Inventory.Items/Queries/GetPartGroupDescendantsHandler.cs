using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartGroupDescendantsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() => Get("/api/v1/inventory/item-groups/{id:guid}/descendants");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var id = Route<Guid>("id");
        var subtree = await PartGroupSubtree.LoadAsync(parts, id, ct);
        var descendants = parts.Groups.Where(x => x.Id != id && subtree.Contains(x.Id));
        var size = Api.PageSize(request.PageSize);
        var page = await PartGroupPage.LoadAsync(descendants, request.IncludeInactive, Api.PageNumber(request.Page), size, ct);
        await Send.OkAsync(page, ct);
    }
}
