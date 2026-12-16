using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreatePartSiteHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{partId:guid}/sites");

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
        PartSiteRules.RequireWritable(part, body);
        Api.RequireVersion(context, part.Version);
        var site = parts.New(new ItemSite { ItemId = partId, CompanyId = scope.CompanyId });
        PartSiteRules.Apply(parts, part, site, body);
        store.Add(site);
        return await parts.StageSiteAsync(part, site, token);
    }, ct);
}
