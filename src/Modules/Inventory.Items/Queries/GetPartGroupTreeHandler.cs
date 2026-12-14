using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartGroupTreeHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<TreeRequest, PageResult<CatalogDto>>
{
    public override void Configure() => Get("/api/v1/inventory/item-groups/tree");

    public override async Task HandleAsync(TreeRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        if (request.ParentId.HasValue && !await parts.Groups.AnyAsync(x => x.Id == request.ParentId, ct))
            throw new ApiException(404, "GroupNotFound", "Group missing.");

        var children = parts.Groups.Where(x => x.ParentItemGroupId == request.ParentId);
        var size = Api.PageSize(request.PageSize);
        var page = await PartGroupPage.LoadAsync(children, request.IncludeInactive, Api.PageNumber(request.Page), size, ct);
        await Send.OkAsync(page, ct);
    }
}
