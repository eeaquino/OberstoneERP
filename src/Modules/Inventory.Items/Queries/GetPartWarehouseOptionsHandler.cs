using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartWarehouseOptionsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/warehouses/options");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await PartWarehousePage.SearchAsync(parts, Route<Guid>("partId"), request, ct);
        var options = page.Items.Select(PartWarehouseMapper.ToOption).ToList();
        await Send.OkAsync(new(options, page.Page, page.PageSize, page.HasMore), ct);
    }
}
