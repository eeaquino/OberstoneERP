using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartBarcodeHandler(IRequestScope scope, PartSetupService parts) : Endpoint<ListRequest, BarcodeDto>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/barcodes/{id:guid}");

    public override Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var part = parts.Part(Route<Guid>("partId"));
        var row = parts.Barcode(part.Id, Route<Guid>("id"));
        Api.SetEtag(HttpContext, row.Version);
        return Send.OkAsync(parts.BarcodeDto(row), ct);
    }
}
