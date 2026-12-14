using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartGroupHandler(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, CatalogDto>
{
    public override void Configure() => Get("/api/v1/inventory/item-groups/{id:guid}");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var id = Route<Guid>("id");
        var group = await parts.Groups.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "GroupNotFound", "Group not found.");
        Api.SetEtag(HttpContext, group.Version);
        await Send.OkAsync(PartGroupMapper.ToDto(group), ct);
    }
}
