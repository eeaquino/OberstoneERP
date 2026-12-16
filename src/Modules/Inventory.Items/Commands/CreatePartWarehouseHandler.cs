using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreatePartWarehouseHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{partId:guid}/warehouses");

    public override async Task HandleAsync(PolicySave request, CancellationToken ct)
    {
        var result = await CreateAsync(Route<Guid>("partId"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"{HttpContext.Request.Path.Value}/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<PolicyDto> CreateAsync(Guid partId, PolicySave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Policies.Assign");
        var part = parts.Part(partId);
        var site = PartWarehouseRules.RequireWritable(parts, part, body);
        Api.RequireVersion(context, part.Version);
        var warehouse = parts.New(new ItemWarehouse { ItemId = partId, CompanyId = scope.CompanyId });
        PartWarehouseRules.Apply(parts, part, warehouse, body);
        store.Add(warehouse);
        return await parts.StageWarehouseAsync(part, site, warehouse, token);
    }, ct);
}
