using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class HydratePartSitesHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<PolicyDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/sites/hydrate");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        PartSetupService.Error(request.Ids == null, "Required", "ids", "IDs required.");
        Api.RequirePermission(scope, "Inventory.Items.Read");
        request.IncludeInactive = true;
        await Send.OkAsync(await PartSitePage.SearchAsync(parts, Route<Guid>("partId"), request, ct), ct);
    }
}
