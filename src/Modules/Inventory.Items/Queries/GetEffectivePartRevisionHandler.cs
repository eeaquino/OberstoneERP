using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetEffectivePartRevisionHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, RevisionDto?>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions/effective");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var date = request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        await Send.OkAsync(Effective(Route<Guid>("partId"), date), ct);
    }

    internal RevisionDto? Effective(Guid partId, DateOnly date)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var rows = parts.Revisions(partId).Where(x => x.Status == RevisionStatus.Released && x.IsDefault &&
            x.EffectiveFrom.HasValue && x.EffectiveFrom <= date && (!x.EffectiveTo.HasValue || x.EffectiveTo > date))
            .Take(2).ToList();
        if (rows.Count > 1)
            throw new ApiException(409, "AmbiguousRevision", "Multiple effective defaults.");
        return rows.Count == 0 ? null : PartRevisionMapper.ToDto(rows[0]);
    }
}
