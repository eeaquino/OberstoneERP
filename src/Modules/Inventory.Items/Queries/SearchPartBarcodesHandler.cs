using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class SearchPartBarcodesHandler(IRequestScope scope, PartSetupService parts) : Endpoint<ListRequest, PageResult<BarcodeDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/barcodes");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        await Send.OkAsync(await PartBarcodePage.ReadAsync(parts, Route<Guid>("partId"), request, ct), ct);
    }
}
