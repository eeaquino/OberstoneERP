using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreateProductFamilyHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() => Post("/api/v1/inventory/product-families");

    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await CreateAsync(request, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"{HttpContext.Request.Path.Value}/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<CatalogDto> CreateAsync(CatalogSave body, CancellationToken ct) => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Families.Create");
        parts.GuardActivationSelection();
        var normalized = ProductFamilySaveRules.Normalize(body);
        var family = new ProductFamily();
        ProductFamilySaveRules.Apply(parts, family, normalized);
        Api.NewEntity(family, scope);
        store.Add(family);

        await store.SaveChangesAsync(token);
        await store.PublishAsync(ProductFamilyMapper.ToChangedEvent(family), token);
        return ProductFamilyMapper.ToDto(family);
    }, ct);
}
