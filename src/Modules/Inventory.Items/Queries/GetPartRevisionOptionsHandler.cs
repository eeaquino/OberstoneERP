using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartRevisionOptionsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions/options");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await PartRevisionPage.SearchAsync(parts, Route<Guid>("partId"), request, ct);
        var options = page.Items.Select(PartRevisionMapper.ToOption).ToList();
        await Send.OkAsync(new PageResult<OptionDto>(options, page.Page, page.PageSize, page.HasMore), ct);
    }
}
