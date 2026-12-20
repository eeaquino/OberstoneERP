using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartBarcodeOptionsHandler(IRequestScope scope, PartSetupService parts) : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/barcodes/options");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await PartBarcodePage.ReadAsync(parts, Route<Guid>("partId"), request, ct);
        var options = page.Items.Select(x => new OptionDto(x.Id, x.Value.Barcode, x.Value.Description ?? x.Value.Barcode,
            x.Version, x.Value.IsActive, x.Value.IsActive ? null : "Inactive")).ToList();
        await Send.OkAsync(new(options, page.Page, page.PageSize, page.HasMore), ct);
    }
}
