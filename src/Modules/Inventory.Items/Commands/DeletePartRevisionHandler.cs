using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class DeletePartRevisionHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() => Delete("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await DeleteAsync(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<RevisionDto> DeleteAsync(Guid partId, Guid id, ActionSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Revision.Delete");
        PartSetupService.Text(body.Reason, "reason", 500, true);
        var part = parts.Part(partId);
        var revision = parts.Revision(partId, id);
        Api.RequireVersion(context, revision.Version);
        if (revision.Status != RevisionStatus.Draft)
            throw new ApiException(409, "ImmutableRevision", "Only drafts may be archived; released revisions require obsolete command.");
        revision.IsDeleted = true;
        revision.DeletedBy = scope.UserId;
        revision.DeletedAt = DateTime.UtcNow;
        revision.TransitionReason = body.Reason;
        parts.Change(revision);
        return await parts.StageRevisionAsync(part, revision, token);
    }, ct);
}
