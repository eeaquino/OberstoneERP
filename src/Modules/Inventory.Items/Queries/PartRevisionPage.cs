using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

internal static class PartRevisionPage
{
    internal static async Task<PageResult<RevisionDto>> SearchAsync(
        PartSetupService parts, Guid partId, ListRequest request, CancellationToken ct)
    {
        var query = parts.Revisions(partId);
        if (request.Search is not null)
            query = query.Where(x => x.RevisionCode.Contains(request.Search));
        if (request.Ids is not null)
        {
            var ids = PartSetupService.ParseIds(request.Ids);
            query = query.Where(x => ids.Contains(x.Id));
        }
        var size = Api.PageSize(request.PageSize);
        var page = Math.Max(1, request.Page);
        var rows = await query.OrderBy(x => x.RevisionCode).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);
        return new(rows.Take(size).Select(PartRevisionMapper.ToDto).ToList(), page, size, rows.Count > size);
    }
}
