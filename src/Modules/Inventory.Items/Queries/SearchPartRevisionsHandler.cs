using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class SearchPartRevisionsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<RevisionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await PartRevisionPage.SearchAsync(parts, Route<Guid>("partId"), request, ct);
        await Send.OkAsync(page, ct);
    }
}
