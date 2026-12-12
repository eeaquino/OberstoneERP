using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreatePartHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<PartSave, PartDto>
{
    private const string PartsRoute = "/api/v1/inventory/parts";

    public override void Configure() => Post(PartsRoute);

    public override async Task HandleAsync(PartSave request, CancellationToken ct)
    {
        var result = await CreateAsync(request, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"{PartsRoute}/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<PartDto> CreateAsync(PartSave body, CancellationToken ct) => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Create");
        var item = parts.New(new Item { CompanyId = scope.CompanyId });
        PartSaveRules.Apply(parts, item, body);
        store.Add(item);

        await store.SaveChangesAsync(token);
        await store.PublishAsync(PartMapper.ToChangedEvent(item), token);
        return parts.Dto(item);
    }, ct);
}
