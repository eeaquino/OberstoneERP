using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class PartGroupMapper
{
    internal static CatalogDto ToDto(ItemGroup group) => new(group.Id, group.Version, group.Code,
        group.Name, group.Description, group.ParentItemGroupId, group.IsActive);

    internal static ItemGroupChangedV1 ToChangedEvent(ItemGroup group) => new()
    {
        TenantId = group.TenantId,
        CompanyId = group.CompanyId,
        Id = group.Id,
        Version = group.Version,
        Code = group.Code,
        Name = group.Name,
        ParentItemGroupId = group.ParentItemGroupId,
        IsActive = group.IsActive
    };
}
