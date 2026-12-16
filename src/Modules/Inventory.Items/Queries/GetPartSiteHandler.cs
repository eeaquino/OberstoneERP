using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartSiteHandler(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, PolicyDto>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/sites/{id:guid}");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var part = parts.Part(Route<Guid>("partId"));
        var id = Route<Guid>("id");
        var site = await parts.Sites(part.Id).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "PolicyNotFound", "Policy not found.");
        var dto = PartSiteMapper.ToDto(parts, part, site);
        Api.SetEtag(HttpContext, dto.Version);
        await Send.OkAsync(dto, ct);
    }
}
