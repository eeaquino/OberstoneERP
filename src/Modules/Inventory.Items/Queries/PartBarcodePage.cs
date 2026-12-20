using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

internal static class PartBarcodePage
{
    internal static async Task<PageResult<BarcodeDto>> ReadAsync(PartSetupService parts, Guid partId, ListRequest body, CancellationToken ct)
    {
        parts.Part(partId);
        var query = parts.Barcodes.Where(x => x.ItemId == partId);
        if (!body.IncludeInactive) query = query.Where(x => x.IsActive);
        if (body.Search != null) query = query.Where(x => x.Barcode.Contains(body.Search));
        if (body.Ids != null)
        {
            var ids = PartSetupService.ParseIds(body.Ids);
            query = query.Where(x => ids.Contains(x.Id));
        }
        var size = Api.PageSize(body.PageSize);
        var page = Math.Max(1, body.Page);
        var rows = await query.OrderBy(x => x.Barcode).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);
        return new(rows.Take(size).Select(parts.BarcodeDto).ToList(), page, size, rows.Count > size);
    }
}
