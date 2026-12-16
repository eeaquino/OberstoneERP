using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class SearchPartWarehousesHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<PolicyDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/warehouses");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        await Send.OkAsync(await PartWarehousePage.SearchAsync(parts, Route<Guid>("partId"), request, ct), ct);
    }
}
