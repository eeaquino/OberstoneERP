using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class UpdateProductFamilyHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() => Put("/api/v1/inventory/product-families/{id:guid}");

    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await UpdateAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<CatalogDto> UpdateAsync(Guid id, CatalogSave body, HttpContext context, CancellationToken ct) =>
        store.WriteAsync(async token =>
        {
            Api.RequirePermission(scope, "Inventory.Items.Families.Edit");
            parts.GuardActivationSelection();
            var normalized = ProductFamilySaveRules.Normalize(body);
            var family = parts.Families.SingleOrDefault(x => x.Id == id)
                ?? throw new ApiException(404, "FamilyNotFound", "Family not found.");
            Api.RequireVersion(context, family.Version);
            if (family.IsActive && !body.IsActive)
                throw new ApiException(422, "ArchiveRequired", "Use the archive action with a reason to deactivate this family.", "isActive");

            ProductFamilySaveRules.Apply(parts, family, normalized);
            Api.Changed(family, scope);
            await store.SaveChangesAsync(token);
            await store.PublishAsync(ProductFamilyMapper.ToChangedEvent(family), token);
            return ProductFamilyMapper.ToDto(family);
        }, ct);
}
