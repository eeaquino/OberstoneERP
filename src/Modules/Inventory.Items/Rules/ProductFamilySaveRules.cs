using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class ProductFamilySaveRules
{
    internal static CatalogSave Normalize(CatalogSave body)
    {
        var normalized = body with
        {
            Code = Code(body.Code, "code"),
            Name = Text(body.Name, "name", 200, true),
            Description = Text(body.Description, "description", 500)
        };
        Error(body.ParentId.HasValue, "NotSupported", "parentId", "Families are not hierarchical.");
        return normalized;
    }

    internal static void Apply(PartSetupService parts, ProductFamily family, CatalogSave body)
    {
        Error(parts.Families.Any(x => x.Id != family.Id && x.Code.ToUpper() == body.Code),
            "DuplicateFamilyCode", "code", "Family code reserved.");
        family.Code = body.Code;
        family.Name = body.Name;
        family.Description = body.Description;
        family.IsActive = body.IsActive;
    }
}
