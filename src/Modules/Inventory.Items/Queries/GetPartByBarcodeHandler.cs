using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartByBarcodeHandler(IRequestScope scope, PartSetupService parts)
    : Endpoint<PartBarcodeLookupRequest, PartBarcodeLookupDto>
{
    public override void Configure() => base.Get("/api/v1/inventory/parts/by-barcode");

    public override Task HandleAsync(PartBarcodeLookupRequest request, CancellationToken ct)
        => Send.OkAsync(Get(request.Barcode), ct);

    internal PartBarcodeLookupDto Get(string? barcode)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var code = PartSetupService.Text(barcode, "barcode", 100, true);
        var match = (from row in parts.Barcodes
                     join parent in parts.Parts on row.ItemId equals parent.Id
                     where row.IsActive && row.Barcode == code && parent.SetupStatus != PartSetupStatus.Archived
                     select new { Row = row, Parent = parent }).SingleOrDefault();
        // Some providers use case- or accent-insensitive equality on the unique index.
        if (match == null || !StringComparer.Ordinal.Equals(match.Row.Barcode, code))
            throw new ApiException(404, "BarcodeNotFound", "Barcode not found.");

        var part = parts.Dto(match.Parent);
        var value = parts.BarcodeDto(match.Row);
        return new(part, value, match.Parent.SetupStatus == PartSetupStatus.Active && part.Validation.IsReady && value.Validation.IsReady);
    }
}
