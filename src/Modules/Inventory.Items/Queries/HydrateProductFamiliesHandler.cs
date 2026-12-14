using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class HydrateProductFamiliesHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() => Get("/api/v1/inventory/product-families/hydrate");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        if (request.Ids is null)
            throw new ApiException(422, "Required", "IDs required for hydration.", "ids");

        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await ProductFamilyPage.SearchAsync(parts, request, includeInactive: true, ct);
        await Send.OkAsync(page, ct);
    }
}
