using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartGroupAffectedPartsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<PartDto>>
{
    public override void Configure() => Get("/api/v1/inventory/item-groups/{id:guid}/affected-parts");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var subtree = await PartGroupSubtree.LoadAsync(parts, Route<Guid>("id"), ct);
        var size = Api.PageSize(request.PageSize);
        var page = Api.PageNumber(request.Page);
        var rows = await parts.Parts.Where(x => subtree.Contains(x.ItemGroupId))
            .OrderBy(x => x.ItemNumber).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);
        var items = rows.Take(size).Select(parts.Dto).ToList();
        await Send.OkAsync(new(items, page, size, rows.Count > size), ct);
    }
}
