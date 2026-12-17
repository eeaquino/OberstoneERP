using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ArchivePartHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, PartDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{id:guid}/archive");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await ArchiveAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<PartDto> ArchiveAsync(Guid id, ActionSave request, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Archive");
        var item = parts.Part(id);
        Api.RequireVersion(context, item.Version);
        if (item.SetupStatus == PartSetupStatus.Archived)
            throw new ApiException(409, "Archived", "Archived part is immutable.");
        PartSetupService.Text(request.Reason, "reason", 500, true);

        item.SetupStatus = PartSetupStatus.Archived;
        parts.Change(item);
        await store.SaveChangesAsync(token);
        await parts.Publish(item, token);
        return parts.Dto(item);
    }, ct);
}
