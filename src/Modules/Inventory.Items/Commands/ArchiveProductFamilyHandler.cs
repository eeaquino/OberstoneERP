using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ArchiveProductFamilyHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, CatalogDto>
{
    public override void Configure() => Post("/api/v1/inventory/product-families/{id:guid}/archive");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await ArchiveAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<CatalogDto> ArchiveAsync(Guid id, ActionSave body, HttpContext context, CancellationToken ct) =>
        store.WriteAsync(async token =>
        {
            Api.RequirePermission(scope, "Inventory.Items.Families.Archive");
            parts.GuardActivationSelection();
            PartSetupService.Text(body.Reason, "reason", 500, true);
            var family = parts.Families.SingleOrDefault(x => x.Id == id)
                ?? throw new ApiException(404, "FamilyNotFound", "Family not found.");
            Api.RequireVersion(context, family.Version);
            if (!family.IsActive)
                throw new ApiException(409, "AlreadyArchived", "This family is already inactive.");

            family.IsActive = false;
            Api.Changed(family, scope);

            await store.PublishAsync(ProductFamilyMapper.ToChangedEvent(family), token);
            await store.SaveChangesAsync(token);
            return ProductFamilyMapper.ToDto(family);
        }, ct);
}
