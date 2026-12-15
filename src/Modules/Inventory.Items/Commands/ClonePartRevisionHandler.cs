using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ClonePartRevisionHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/clone");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await CloneAsync(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"/api/v1/inventory/parts/{result.PartId}/revisions/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<RevisionDto> CloneAsync(Guid partId, Guid id, ActionSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Revision.Clone");
        parts.GuardActivationSelection();
        var part = parts.Part(partId);
        var source = parts.Revision(partId, id);
        Api.RequireVersion(context, source.Version);
        PartRevisionLifecycle.RequireOpenParent(part);
        var copy = parts.New(new ItemRevision
        {
            CompanyId = scope.CompanyId, ItemId = partId, ClonedFromRevisionId = source.Id
        });
        PartRevisionSaveRules.Apply(store, copy, new(body.Code ?? "", source.ChangeDescription,
            source.EffectiveFrom, source.EffectiveTo, source.IsDefault, source.Notes));
        store.Add(copy);
        return await parts.StageRevisionAsync(part, copy, token);
    }, ct);
}
