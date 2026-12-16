using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

internal static class PartWarehousePage
{
    internal static async Task<PageResult<PolicyDto>> SearchAsync(
        PartSetupService parts, Guid partId, ListRequest request, CancellationToken ct)
    {
        var part = parts.Part(partId);
        var size = Api.PageSize(request.PageSize);
        var page = Math.Max(1, request.Page);
        var query = parts.Warehouses(partId);
        if (!request.IncludeInactive) query = query.Where(x => x.IsActive);
        if (request.Ids != null)
        {
            var ids = PartSetupService.ParseIds(request.Ids);
            query = query.Where(x => ids.Contains(x.Id));
        }
        var rows = await query.OrderBy(x => x.WarehouseId).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);
        return new(rows.Take(size).Select(x => PartWarehouseMapper.ToDto(parts, part, x)).ToList(), page, size, rows.Count > size);
    }
}
