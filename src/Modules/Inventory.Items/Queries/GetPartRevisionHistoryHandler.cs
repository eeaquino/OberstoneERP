using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartRevisionHistoryHandler(IModuleStore<InventoryItemsModule> store, PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, PageResult<RevisionHistoryDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/history");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var revisionId = Route<Guid>("id");
        parts.Revision(Route<Guid>("partId"), revisionId);
        var size = Api.PageSize(request.PageSize);
        var page = Api.PageNumber(request.Page);
        var rows = await store.Query<RevisionTransition>()
            .Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId && x.RevisionId == revisionId)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .Skip(Api.PageOffset(page, size)).Take(size + 1).ToListAsync(ct);
        var history = rows.Take(size).Select(x => new RevisionHistoryDto(x.Id, x.RevisionId, x.FromStatus,
            x.ToStatus, x.Reason, x.CreatedBy, x.CreatedAt)).ToList();
        await Send.OkAsync(new PageResult<RevisionHistoryDto>(history, page, size, rows.Count > size), ct);
    }
}
