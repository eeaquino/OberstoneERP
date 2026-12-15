using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class GetPartRevisionDifferencesHandler(PartSetupService parts, IRequestScope scope)
    : Endpoint<DifferenceRequest, IReadOnlyList<RevisionDifferenceDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/{partId:guid}/revisions/differences");

    public override async Task HandleAsync(DifferenceRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var partId = Route<Guid>("partId");
        var left = parts.Revision(partId, request.LeftId);
        var right = parts.Revision(partId, request.RightId);
        var differences = new List<RevisionDifferenceDto>();
        Compare("specification", left.ChangeDescription, right.ChangeDescription);
        Compare("notes", left.Notes, right.Notes);
        Compare("effectiveFrom", left.EffectiveFrom?.ToString("yyyy-MM-dd"), right.EffectiveFrom?.ToString("yyyy-MM-dd"));
        Compare("effectiveTo", left.EffectiveTo?.ToString("yyyy-MM-dd"), right.EffectiveTo?.ToString("yyyy-MM-dd"));
        Compare("isDefault", left.IsDefault.ToString(), right.IsDefault.ToString());
        await Send.OkAsync(differences, ct);

        void Compare(string field, string? before, string? after)
        {
            if (before != after) differences.Add(new(field, before, after));
        }
    }
}
