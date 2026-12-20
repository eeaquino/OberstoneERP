using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreatePartBarcodeHandler(IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<BarcodeSave, BarcodeDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{partId:guid}/barcodes");

    public override async Task HandleAsync(BarcodeSave request, CancellationToken ct)
    {
        var result = await CreateAsync(Route<Guid>("partId"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<BarcodeDto> CreateAsync(Guid partId, BarcodeSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Barcodes.Create");
        var part = parts.Part(partId);
        if (part.SetupStatus == PartSetupStatus.Archived) throw new ApiException(409, "Archived", "Archived parent.");
        Api.RequireVersion(context, part.Version);
        var row = parts.New(new ItemBarcode { CompanyId = scope.CompanyId, ItemId = partId });
        PartBarcodeRules.Apply(parts, part, row, body);
        store.Add(row);
        return await parts.StageBarcodeAsync(part, row, token);
    }, ct);
}
