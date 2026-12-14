using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

internal static class PartGroupSubtree
{
    internal static async Task<Guid[]> LoadAsync(PartSetupService parts, Guid id, CancellationToken ct)
    {
        if (!await parts.Groups.AnyAsync(x => x.Id == id, ct))
            throw new ApiException(404, "GroupNotFound", "Group missing.");

        var visited = new HashSet<Guid> { id };
        var frontier = new[] { id };
        var depth = 0;
        while (frontier.Length > 0)
        {
            if (++depth > 256)
                throw new ApiException(409, "HierarchyTooDeep", "Hierarchy traversal exceeded 256 levels.");
            var children = await parts.Groups
                .Where(x => x.ParentItemGroupId.HasValue && frontier.Contains(x.ParentItemGroupId.Value))
                .OrderBy(x => x.Id).Select(x => x.Id).Take(1001 - visited.Count).ToListAsync(ct);
            if (children.Count + visited.Count > 1000)
                throw new ApiException(409, "HierarchyTooLarge", "Subtree exceeds the 1000-group bounded impact-preview budget.");
            frontier = children.Where(visited.Add).ToArray();
        }
        return visited.ToArray();
    }
}
