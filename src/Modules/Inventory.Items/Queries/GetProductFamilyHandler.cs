using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetProductFamilyHandler(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, CatalogDto>
{
    public override void Configure() => Get("/api/v1/inventory/product-families/{id:guid}");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var id = Route<Guid>("id");
        var family = await parts.Families.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "FamilyNotFound", "Family not found.");
        Api.SetEtag(HttpContext, family.Version);
        await Send.OkAsync(ProductFamilyMapper.ToDto(family), ct);
    }
}
