using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class DeactivatePartHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, PartDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{id:guid}/deactivate");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await DeactivateAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<PartDto> DeactivateAsync(Guid id, ActionSave request, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Deactivate");
        var item = parts.Part(id);
        Api.RequireVersion(context, item.Version);
        if (item.SetupStatus == PartSetupStatus.Archived)
            throw new ApiException(409, "Archived", "Archived part is immutable.");
        if (item.SetupStatus != PartSetupStatus.Active)
            throw new ApiException(409, "InvalidTransition", "Only active parts can deactivate.", "setupStatus");
        PartSetupService.Text(request.Reason, "reason", 500, true);

        item.SetupStatus = PartSetupStatus.Inactive;
        parts.Change(item);
        await store.SaveChangesAsync(token);
        await parts.Publish(item, token);
        return parts.Dto(item);
    }, ct);
}
