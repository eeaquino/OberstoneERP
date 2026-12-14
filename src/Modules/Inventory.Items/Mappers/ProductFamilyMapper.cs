using OberstoneERP.Modules.Inventory.Items.Contracts;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class ProductFamilyMapper
{
    internal static CatalogDto ToDto(ProductFamily family) => new(family.Id, family.Version, family.Code,
        family.Name, family.Description, null, family.IsActive);

    internal static ProductFamilyChangedV1 ToChangedEvent(ProductFamily family) => new()
    {
        TenantId = family.TenantId,
        CompanyId = family.CompanyId,
        Id = family.Id,
        Version = family.Version,
        Code = family.Code,
        Name = family.Name,
        IsActive = family.IsActive
    };
}
