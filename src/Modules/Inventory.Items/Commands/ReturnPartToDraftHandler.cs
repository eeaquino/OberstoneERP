using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ReturnPartToDraftHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, PartDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{id:guid}/return-to-draft");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await ReturnToDraftAsync(Route<Guid>("id"), HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<PartDto> ReturnToDraftAsync(Guid id, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Edit");
        var item = parts.Part(id);
        Api.RequireVersion(context, item.Version);
        if (item.SetupStatus == PartSetupStatus.Archived)
            throw new ApiException(409, "Archived", "Archived part is immutable.");
        if (item.SetupStatus != PartSetupStatus.Inactive)
            throw new ApiException(409, "InvalidTransition", "Only inactive parts can return to draft.", "setupStatus");

        item.SetupStatus = PartSetupStatus.Draft;
        parts.Change(item);
        await store.SaveChangesAsync(token);
        await parts.Publish(item, token);
        return parts.Dto(item);
    }, ct);
}
