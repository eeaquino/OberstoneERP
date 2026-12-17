using FastEndpoints;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Queries;

public sealed class ValidatePartHandler(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, PartDto>
{
    public override void Configure() => Post("/api/v1/inventory/parts/{id:guid}/validate");

    public override Task HandleAsync(ListRequest request, CancellationToken ct)
        => Send.OkAsync(ValidatePart(Route<Guid>("id")), ct);

    internal PartDto ValidatePart(Guid id)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        return parts.Dto(parts.Part(id));
    }
}
