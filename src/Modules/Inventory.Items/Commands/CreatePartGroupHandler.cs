using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreatePartGroupHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() => Post("/api/v1/inventory/item-groups");

    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await CreateAsync(request, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"{HttpContext.Request.Path.Value}/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<CatalogDto> CreateAsync(CatalogSave body, CancellationToken ct) => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Groups.Create");
        parts.GuardActivationSelection();
        var normalized = PartGroupSaveRules.Normalize(body);
        var group = parts.New(new ItemGroup { CompanyId = scope.CompanyId });
        PartGroupSaveRules.Apply(store, parts, group, normalized);
        store.Add(group);

        await store.SaveChangesAsync(token);
        await store.PublishAsync(PartGroupMapper.ToChangedEvent(group), token);
        return PartGroupMapper.ToDto(group);
    }, ct);
}
