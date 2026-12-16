using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

public sealed partial class PartSetupService
{
    internal IQueryable<ItemWarehouse> Warehouses(Guid partId) => Scoped<ItemWarehouse>()
        .Where(x => x.CompanyId == scope.CompanyId && x.ItemId == partId);

    internal async Task<PolicyDto> StageWarehouseAsync(Item part, ItemSite site, ItemWarehouse warehouse, CancellationToken ct)
    {
        var dto = PartWarehouseMapper.ToDto(this, part, warehouse, site);
        Rules.PartWarehouseRules.RequireRange(dto.Effective);
        if (part.SetupStatus == PartSetupStatus.Active && warehouse.IsActive && !dto.Validation.IsReady)
        {
            var issue = dto.Validation.Issues[0];
            throw new ApiException(422, issue.Code, issue.Message, issue.Field);
        }
        Change(part);
        part.SetupStatus = PartSetupStatus.Draft;
        await store.SaveChangesAsync(ct);
        await Publish(part, ct);
        return dto;
    }
}
