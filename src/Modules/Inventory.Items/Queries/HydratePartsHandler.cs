using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class HydratePartsHandler(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, PageResult<PartDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/hydrate");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        if (request.Ids is null)
            throw new ApiException(422, "Required", "IDs required for hydration.", "ids");

        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await PartPage.LoadAsync(parts, request, includeInactive: true, ct);
        await Send.OkAsync(page, ct);
    }
}
