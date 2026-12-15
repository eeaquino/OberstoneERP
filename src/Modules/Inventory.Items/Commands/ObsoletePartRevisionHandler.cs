using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ObsoletePartRevisionHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/obsolete");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await ObsoleteAsync(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<RevisionDto> ObsoleteAsync(Guid partId, Guid id, ActionSave body, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Revision.Obsolete");
        parts.GuardActivationSelection();
        var part = parts.Part(partId);
        var revision = parts.Revision(partId, id);
        Api.RequireVersion(context, revision.Version);
        return await new PartRevisionLifecycle(store, scope, parts)
            .TransitionAsync(part, revision, RevisionAction.Obsolete, body.Reason, token);
    }, ct);
}
