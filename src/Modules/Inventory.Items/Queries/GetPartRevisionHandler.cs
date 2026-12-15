using FastEndpoints;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartRevisionHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<ListRequest, RevisionDto>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = GetRevision(Route<Guid>("partId"), Route<Guid>("id"));
        Api.SetEtag(HttpContext, result.Version);
        await Send.OkAsync(result, ct);
    }

    internal RevisionDto GetRevision(Guid partId, Guid id)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        return PartRevisionMapper.ToDto(parts.Revision(partId, id));
    }
}
