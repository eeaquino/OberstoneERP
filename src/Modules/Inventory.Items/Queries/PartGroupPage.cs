using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

internal static class PartGroupPage
{
    internal static Task<PageResult<CatalogDto>> SearchAsync(
        PartSetupService parts, ListRequest request, bool includeInactive, CancellationToken ct)
    {
        var query = parts.Groups;
        var size = Api.PageSize(request.PageSize);
        if (request.Ids is not null)
        {
            var ids = PartSetupService.ParseIds(request.Ids);
            query = query.Where(x => ids.Contains(x.Id));
        }
        if (request.Search is not null)
        {
            var search = request.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search));
        }
        return LoadAsync(query, includeInactive, Math.Max(1, request.Page), size, ct);
    }

    internal static async Task<PageResult<CatalogDto>> LoadAsync(
        IQueryable<ItemGroup> query, bool includeInactive, int page, int size, CancellationToken ct)
    {
        if (!includeInactive)
            query = query.Where(x => x.IsActive);
        var rows = await query.OrderBy(x => x.Code).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);
        return new(rows.Take(size).Select(PartGroupMapper.ToDto).ToList(), page, size, rows.Count > size);
    }
}
