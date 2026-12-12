using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

internal static class PartPage
{
    internal static async Task<PageResult<PartDto>> LoadAsync(
        PartSetupService parts, ListRequest request, bool includeInactive, CancellationToken ct)
    {
        var query = parts.Parts;
        if (!includeInactive)
            query = query.Where(x => x.SetupStatus != PartSetupStatus.Archived);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.ItemNumber.ToLower().Contains(search)
                || x.Name.ToLower().Contains(search)
                || (x.SearchKeywords != null && x.SearchKeywords.ToLower().Contains(search)));
        }

        if (request.Ids is not null)
        {
            var ids = PartSetupService.ParseIds(request.Ids);
            query = query.Where(x => ids.Contains(x.Id));
        }

        var page = Math.Max(1, request.Page);
        var size = Api.PageSize(request.PageSize);
        var rows = await query.OrderBy(x => x.ItemNumber).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);

        var items = rows.Take(size).Select(parts.Dto).ToList();
        return new(items, page, size, rows.Count > size);
    }
}
