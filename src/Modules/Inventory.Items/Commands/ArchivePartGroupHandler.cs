using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ArchivePartGroupHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, CatalogDto>
{
    public override void Configure() => Post("/api/v1/inventory/item-groups/{id:guid}/archive");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await ArchiveAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<CatalogDto> ArchiveAsync(Guid id, ActionSave body, HttpContext context, CancellationToken ct) =>
        store.WriteAsync(async token =>
        {
            Api.RequirePermission(scope, "Inventory.Items.Groups.Archive");
            parts.GuardActivationSelection();
            PartSetupService.Text(body.Reason, "reason", 500, true);
            var group = parts.Groups.SingleOrDefault(x => x.Id == id)
                ?? throw new ApiException(404, "GroupNotFound", "Group not found.");
            Api.RequireVersion(context, group.Version);
            if (!group.IsActive)
                throw new ApiException(409, "AlreadyArchived", "This group is already inactive.");

            group.IsActive = false;
            parts.Change(group);

            await store.PublishAsync(PartGroupMapper.ToChangedEvent(group), token);
            await store.SaveChangesAsync(token);
            return PartGroupMapper.ToDto(group);
        }, ct);
}
