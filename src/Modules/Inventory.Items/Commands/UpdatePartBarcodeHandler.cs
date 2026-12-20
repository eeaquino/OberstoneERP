using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class UpdatePartBarcodeHandler(IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<BarcodeSave, BarcodeDto>
{
    public override void Configure() => Put("/api/v1/inventory/parts/{partId:guid}/barcodes/{id:guid}");

    public override async Task HandleAsync(BarcodeSave request, CancellationToken ct)
    {
        var result = await UpdateAsync(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<BarcodeDto> UpdateAsync(Guid partId, Guid id, BarcodeSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Barcodes.Edit");
        var part = parts.Part(partId);
        if (part.SetupStatus == PartSetupStatus.Archived) throw new ApiException(409, "Archived", "Archived parent.");
        var row = parts.Barcode(partId, id);
        Api.RequireVersion(context, row.Version);
        PartBarcodeRules.Apply(parts, part, row, body);
        parts.Change(row);
        return await parts.StageBarcodeAsync(part, row, token);
    }, ct);
}
