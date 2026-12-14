using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetProductFamilyOptionsHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/product-families/options");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await ProductFamilyPage.SearchAsync(parts, request, request.IncludeInactive, ct);
        var items = page.Items.Select(x => new OptionDto(x.Id, x.Code, x.Name, x.Version,
            x.IsActive, x.IsActive ? null : "Inactive.")).ToList();
        await Send.OkAsync(new(items, page.Page, page.PageSize, page.HasMore), ct);
    }
}
