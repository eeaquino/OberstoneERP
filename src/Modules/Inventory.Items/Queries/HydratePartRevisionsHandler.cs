using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class HydratePartRevisionsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<RevisionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions/hydrate");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        PartSetupService.Error(request.Ids is null, "Required", "ids", "IDs required for hydration.");
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await PartRevisionPage.SearchAsync(parts, Route<Guid>("partId"), request, ct);
        await Send.OkAsync(page, ct);
    }
}
