using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class UpdatePartSiteHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() => Put("/api/v1/inventory/parts/{partId:guid}/sites/{id:guid}");

    public override async Task HandleAsync(PolicySave request, CancellationToken ct)
    {
        var result = await UpdateAsync(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<PolicyDto> UpdateAsync(Guid partId, Guid id, PolicySave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Policies.Edit");
        var part = parts.Part(partId);
        PartSiteRules.RequireWritable(part, body);
        var site = parts.Sites(partId).SingleOrDefault(x => x.Id == id)
            ?? throw new ApiException(404, "PolicyNotFound", "Site policy missing.");
        Api.RequireVersion(context, site.Version);
        PartSiteRules.Apply(parts, part, site, body);
        parts.Change(site);
        return await parts.StageSiteAsync(part, site, token);
    }, ct);
}
