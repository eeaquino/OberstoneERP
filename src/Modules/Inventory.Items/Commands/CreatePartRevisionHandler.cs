using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class CreatePartRevisionHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<RevisionSave, RevisionDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{partId:guid}/revisions");

    public override async Task HandleAsync(RevisionSave request, CancellationToken ct)
    {
        var result = await CreateAsync(Route<Guid>("partId"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"/api/v1/inventory/parts/{result.PartId}/revisions/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<RevisionDto> CreateAsync(Guid partId, RevisionSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Revision.Create");
        var part = parts.Part(partId);
        if (part.SetupStatus == PartSetupStatus.Archived) throw new ApiException(409, "Archived", "Archived parent.");
        var revision = parts.New(new ItemRevision { ItemId = partId, CompanyId = scope.CompanyId });
        Api.RequireVersion(context, part.Version);
        PartRevisionSaveRules.Apply(store, revision, body);
        store.Add(revision);
        return await parts.StageRevisionAsync(part, revision, token);
    }, ct);
}
