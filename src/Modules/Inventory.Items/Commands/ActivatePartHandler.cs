using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ActivatePartHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, PartDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{id:guid}/activate");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await ActivateAsync(Route<Guid>("id"), HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal Task<PartDto> ActivateAsync(Guid id, HttpContext context, CancellationToken ct)
        => store.WriteAsync(async token =>
    {
        Api.RequirePermission(scope, "Inventory.Items.Activate");
        parts.GuardActivationSelection();
        var item = parts.Part(id);
        Api.RequireVersion(context, item.Version);
        if (item.SetupStatus == PartSetupStatus.Archived)
            throw new ApiException(409, "Archived", "Archived part is immutable.");
        if (item.SetupStatus is not (PartSetupStatus.Draft or PartSetupStatus.Inactive))
            throw new ApiException(409, "InvalidTransition", "Only draft or inactive parts can activate.", "setupStatus");

        var readiness = parts.Validate(item);
        if (!readiness.IsReady)
        {
            var issue = readiness.Issues[0];
            throw new ApiException(422, issue.Code, issue.Message, issue.Field);
        }

        item.SetupStatus = PartSetupStatus.Active;
        item.HasBeenActivated = true;
        parts.Change(item);
        await store.SaveChangesAsync(token);
        await parts.Publish(item, token);
        return parts.Dto(item);
    }, ct);
}
