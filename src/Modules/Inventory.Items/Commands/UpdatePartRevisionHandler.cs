using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class UpdatePartRevisionHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<RevisionSave, RevisionDto>
{
    public override void Configure() => Put("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}");

    public override async Task HandleAsync(RevisionSave request, CancellationToken ct)
    {
        var result = await UpdateAsync(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<RevisionDto> UpdateAsync(Guid partId, Guid id, RevisionSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Revision.Edit");
        var part = parts.Part(partId);
        if (part.SetupStatus == PartSetupStatus.Archived) throw new ApiException(409, "Archived", "Archived parent.");
        var revision = parts.Revision(partId, id);
        Api.RequireVersion(context, revision.Version);
        PartRevisionSaveRules.Apply(store, revision, body);
        parts.Change(revision);
        return await parts.StageRevisionAsync(part, revision, token);
    }, ct);
}
