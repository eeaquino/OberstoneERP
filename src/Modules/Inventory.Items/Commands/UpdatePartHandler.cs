using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class UpdatePartHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<PartSave, PartDto>
{
    public override void Configure() => Put("/api/v1/inventory/parts/{id:guid}");

    public override async Task HandleAsync(PartSave request, CancellationToken ct)
    {
        var result = await UpdateAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<PartDto> UpdateAsync(Guid id, PartSave body, HttpContext context, CancellationToken ct) =>
        store.WriteAsync(async token =>
        {
            Api.RequirePermission(scope, "Inventory.Items.Edit");
            var item = parts.Part(id);
            Api.RequireVersion(context, item.Version);
            if (item.SetupStatus == PartSetupStatus.Archived)
                throw new ApiException(409, "Archived", "Archived part cannot be edited.");

            PartSaveRules.Apply(parts, item, body);
            parts.Change(item);
            item.SetupStatus = PartSetupStatus.Draft;

            await store.SaveChangesAsync(token);
            await store.PublishAsync(PartMapper.ToChangedEvent(item), token);
            return parts.Dto(item);
        }, ct);
}
