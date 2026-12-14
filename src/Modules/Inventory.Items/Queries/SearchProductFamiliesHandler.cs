using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class SearchProductFamiliesHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() => Get("/api/v1/inventory/product-families");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await ProductFamilyPage.SearchAsync(parts, request, request.IncludeInactive, ct);
        await Send.OkAsync(page, ct);
    }
}
