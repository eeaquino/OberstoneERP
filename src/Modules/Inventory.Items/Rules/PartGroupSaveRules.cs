using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class PartGroupSaveRules
{
    internal static CatalogSave Normalize(CatalogSave body) => body with
    {
        Code = Code(body.Code, "code"),
        Name = Text(body.Name, "name", 200, true),
        Description = Text(body.Description, "description", 500)
    };

    internal static void Apply(IModuleStore<InventoryItemsModule> store, PartSetupService parts,
        ItemGroup group, CatalogSave body)
    {
        // Deleted codes remain reserved within their owning tenant and company.
        Error(store.Query<ItemGroup>().Any(x => x.TenantId == group.TenantId && x.CompanyId == group.CompanyId
            && x.Id != group.Id && x.Code.ToUpper() == body.Code), "DuplicateGroupCode", "code", "Group code reserved.");

        var seen = new HashSet<Guid> { group.Id };
        var parentId = body.ParentId;
        while (parentId.HasValue)
        {
            Error(seen.Count >= 256, "HierarchyTooDeep", "parentId", "Hierarchy depth is limited to 255 levels.");
            Error(!seen.Add(parentId.Value), "GroupCycle", "parentId", "Group hierarchy must be acyclic.");
            var parent = parts.Groups.SingleOrDefault(x => x.Id == parentId)
                ?? throw new ApiException(422, "ReferenceNotReady", "Parent group missing in this scope.", "parentId");
            Error(!parent.IsActive, "InactiveReference", "parentId", "Parent is inactive.");
            parentId = parent.ParentItemGroupId;
        }

        // Only the edited group's level is recalculated. Never leave descendants at stale levels.
        Error(group.ParentItemGroupId != body.ParentId && parts.Groups.Any(x => x.ParentItemGroupId == group.Id),
            "GroupHasChildren", "parentId", "Move all child groups, including inactive ones, before changing this group's parent.");

        group.Code = body.Code;
        group.Name = body.Name;
        group.Description = body.Description;
        group.ParentItemGroupId = body.ParentId;
        group.Level = seen.Count - 1;
        group.HierarchyPath = null;
        group.IsActive = body.IsActive;
    }
}
