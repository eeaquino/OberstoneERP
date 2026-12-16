using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

public sealed partial class PartSetupService
{
    internal IQueryable<ItemSite> Sites(Guid partId) => Scoped<ItemSite>()
        .Where(x => x.CompanyId == scope.CompanyId && x.ItemId == partId);

    internal async Task<PolicyDto> StageSiteAsync(Item part, ItemSite site, CancellationToken ct)
    {
        var dto = PartSiteMapper.ToDto(this, part, site);
        if (part.SetupStatus == PartSetupStatus.Active && site.IsActive && !dto.Validation.IsReady)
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
