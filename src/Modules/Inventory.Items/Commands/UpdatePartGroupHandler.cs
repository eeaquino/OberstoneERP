using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class UpdatePartGroupHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() => Put("/api/v1/inventory/item-groups/{id:guid}");

    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await UpdateAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<CatalogDto> UpdateAsync(Guid id, CatalogSave body, HttpContext context, CancellationToken ct) =>
        store.WriteAsync(async token =>
        {
            Api.RequirePermission(scope, "Inventory.Items.Groups.Edit");
            parts.GuardActivationSelection();
            var normalized = PartGroupSaveRules.Normalize(body);
            var group = parts.Groups.SingleOrDefault(x => x.Id == id)
                ?? throw new ApiException(404, "GroupNotFound", "Group not found.");
            Api.RequireVersion(context, group.Version);
            if (group.IsActive && !body.IsActive)
                throw new ApiException(422, "ArchiveRequired", "Use the archive action with a reason to deactivate this group.", "isActive");

            PartGroupSaveRules.Apply(store, parts, group, normalized);
            parts.Change(group);
            await store.SaveChangesAsync(token);
            await store.PublishAsync(PartGroupMapper.ToChangedEvent(group), token);
            return PartGroupMapper.ToDto(group);
        }, ct);
}
