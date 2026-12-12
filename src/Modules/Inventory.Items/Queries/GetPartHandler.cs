using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartHandler(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, PartDto>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{id:guid}");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var id = Route<Guid>("id");
        var part = await parts.Parts.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "PartNotFound", "Part not found.");

        Api.SetEtag(HttpContext, part.Version);
        await Send.OkAsync(parts.Dto(part), ct);
    }
}
