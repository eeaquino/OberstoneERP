using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items.Endpoints;
public sealed class PartsListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<PartDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.List(request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartsHydrateEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<PartDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/hydrate"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.HydrateParts(request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartGetEndpoint(PartSetupService service) : Endpoint<ListRequest, PartDto>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.Get(Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartCreateEndpoint(PartSetupService service) : Endpoint<PartSave, PartDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts"); }
    public override async Task HandleAsync(PartSave request, CancellationToken ct)
    {
        var result = await service.Save(null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = "/api/v1/inventory/parts/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class PartUpdateEndpoint(PartSetupService service) : Endpoint<PartSave, PartDto>
{
    public override void Configure() { Put("/api/v1/inventory/parts/{id:guid}"); }
    public override async Task HandleAsync(PartSave request, CancellationToken ct)
    {
        var result = await service.Save(Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartActivateEndpoint(PartSetupService service) : Endpoint<ActionSave, PartDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{id:guid}/activate"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.Action(Route<Guid>("id"), "Activate", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartDeactivateEndpoint(PartSetupService service) : Endpoint<ActionSave, PartDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{id:guid}/deactivate"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.Action(Route<Guid>("id"), "Deactivate", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartCloneEndpoint(PartSetupService service) : Endpoint<ActionSave, PartDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{id:guid}/clone"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.Action(Route<Guid>("id"), "Clone", request, HttpContext, ct);
        HttpContext.Response.Headers.Location = "/api/v1/inventory/parts/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class PartArchiveEndpoint(PartSetupService service) : Endpoint<ActionSave, PartDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{id:guid}/archive"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.Action(Route<Guid>("id"), "Archive", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class PartLifecycleEndpoint(PartSetupService service) : Endpoint<ActionSave, PartDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{id:guid}/lifecycle"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.Action(Route<Guid>("id"), "Lifecycle", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class GroupListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() { Get("/api/v1/inventory/item-groups"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.CatalogList(true, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class GroupHydrateEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() { Get("/api/v1/inventory/item-groups/hydrate"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.HydrateCatalog(true, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class GroupOptionsEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() { Get("/api/v1/inventory/item-groups/options"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.CatalogOptions(true, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class GroupGetEndpoint(PartSetupService service) : Endpoint<ListRequest, CatalogDto>
{
    public override void Configure() { Get("/api/v1/inventory/item-groups/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.CatalogGet(true, Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class GroupCreateEndpoint(PartSetupService service) : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() { Post("/api/v1/inventory/item-groups"); }
    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await service.CatalogSave(true, null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class GroupUpdateEndpoint(PartSetupService service) : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() { Put("/api/v1/inventory/item-groups/{id:guid}"); }
    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await service.CatalogSave(true, Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class FamilyListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() { Get("/api/v1/inventory/product-families"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.CatalogList(false, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class FamilyHydrateEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<CatalogDto>>
{
    public override void Configure() { Get("/api/v1/inventory/product-families/hydrate"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.HydrateCatalog(false, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class FamilyOptionsEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() { Get("/api/v1/inventory/product-families/options"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.CatalogOptions(false, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class FamilyGetEndpoint(PartSetupService service) : Endpoint<ListRequest, CatalogDto>
{
    public override void Configure() { Get("/api/v1/inventory/product-families/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.CatalogGet(false, Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class FamilyCreateEndpoint(PartSetupService service) : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() { Post("/api/v1/inventory/product-families"); }
    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await service.CatalogSave(false, null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class FamilyUpdateEndpoint(PartSetupService service) : Endpoint<CatalogSave, CatalogDto>
{
    public override void Configure() { Put("/api/v1/inventory/product-families/{id:guid}"); }
    public override async Task HandleAsync(CatalogSave request, CancellationToken ct)
    {
        var result = await service.CatalogSave(false, Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<RevisionDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/revisions"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.RevisionList(Route<Guid>("partId"), request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionHydrateEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<RevisionDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/revisions/hydrate"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.HydrateRevisions(Route<Guid>("partId"), request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionGetEndpoint(PartSetupService service) : Endpoint<ListRequest, RevisionDto>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.RevisionGet(Route<Guid>("partId"), Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionOptionsEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/revisions/options"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.RevisionOptions(Route<Guid>("partId"), request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class EffectiveRevisionEndpoint(PartSetupService service) : Endpoint<ListRequest, RevisionDto?>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/revisions/effective"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.EffectiveRevision(Route<Guid>("partId"), request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow));
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionCreateEndpoint(PartSetupService service) : Endpoint<RevisionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions"); }
    public override async Task HandleAsync(RevisionSave request, CancellationToken ct)
    {
        var result = await service.RevisionSave(Route<Guid>("partId"), null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = "/api/v1/inventory/parts/" + result.PartId + "/revisions/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class RevisionUpdateEndpoint(PartSetupService service) : Endpoint<RevisionSave, RevisionDto>
{
    public override void Configure() { Put("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}"); }
    public override async Task HandleAsync(RevisionSave request, CancellationToken ct)
    {
        var result = await service.RevisionSave(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionSubmitEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/submit"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "Submit", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionApproveEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/approve"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "Approve", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionRejectEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/reject"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "Reject", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionReturnToDraftEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/return-to-draft"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "ReturnToDraft", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionReleaseEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/release"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "Release", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionObsoleteEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/obsolete"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "Obsolete", request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class RevisionCloneEndpoint(PartSetupService service) : Endpoint<ActionSave, RevisionDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/clone"); }
    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await service.RevisionAction(Route<Guid>("partId"), Route<Guid>("id"), "Clone", request, HttpContext, ct);
        HttpContext.Response.Headers.Location = "/api/v1/inventory/parts/" + result.PartId + "/revisions/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class SitePolicyListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<PolicyDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/sites"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.PolicyList(Route<Guid>("partId"), true, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class SitePolicyGetEndpoint(PartSetupService service) : Endpoint<ListRequest, PolicyDto>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/sites/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.PolicyGet(Route<Guid>("partId"), true, Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class SitePolicyCreateEndpoint(PartSetupService service) : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/sites"); }
    public override async Task HandleAsync(PolicySave request, CancellationToken ct)
    {
        var result = await service.PolicySave(Route<Guid>("partId"), true, null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class SitePolicyUpdateEndpoint(PartSetupService service) : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() { Put("/api/v1/inventory/parts/{partId:guid}/sites/{id:guid}"); }
    public override async Task HandleAsync(PolicySave request, CancellationToken ct)
    {
        var result = await service.PolicySave(Route<Guid>("partId"), true, Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class WarehousePolicyListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<PolicyDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/warehouses"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.PolicyList(Route<Guid>("partId"), false, request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class WarehousePolicyGetEndpoint(PartSetupService service) : Endpoint<ListRequest, PolicyDto>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/warehouses/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.PolicyGet(Route<Guid>("partId"), false, Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class WarehousePolicyCreateEndpoint(PartSetupService service) : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/warehouses"); }
    public override async Task HandleAsync(PolicySave request, CancellationToken ct)
    {
        var result = await service.PolicySave(Route<Guid>("partId"), false, null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class WarehousePolicyUpdateEndpoint(PartSetupService service) : Endpoint<PolicySave, PolicyDto>
{
    public override void Configure() { Put("/api/v1/inventory/parts/{partId:guid}/warehouses/{id:guid}"); }
    public override async Task HandleAsync(PolicySave request, CancellationToken ct)
    {
        var result = await service.PolicySave(Route<Guid>("partId"), false, Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class BarcodeListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<BarcodeDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/barcodes"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.BarcodeList(Route<Guid>("partId"), request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class BarcodeGetEndpoint(PartSetupService service) : Endpoint<ListRequest, BarcodeDto>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/barcodes/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.BarcodeGet(Route<Guid>("partId"), Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class BarcodeCreateEndpoint(PartSetupService service) : Endpoint<BarcodeSave, BarcodeDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/barcodes"); }
    public override async Task HandleAsync(BarcodeSave request, CancellationToken ct)
    {
        var result = await service.BarcodeSave(Route<Guid>("partId"), null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class BarcodeUpdateEndpoint(PartSetupService service) : Endpoint<BarcodeSave, BarcodeDto>
{
    public override void Configure() { Put("/api/v1/inventory/parts/{partId:guid}/barcodes/{id:guid}"); }
    public override async Task HandleAsync(BarcodeSave request, CancellationToken ct)
    {
        var result = await service.BarcodeSave(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

public sealed class AlternativeListEndpoint(PartSetupService service) : Endpoint<ListRequest, PageResult<AlternativeDto>>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/alternatives"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.AlternativeList(Route<Guid>("partId"), request);
        await Send.OkAsync(result, ct);
    }
}

public sealed class AlternativeGetEndpoint(PartSetupService service) : Endpoint<ListRequest, AlternativeDto>
{
    public override void Configure() { Get("/api/v1/inventory/parts/{partId:guid}/alternatives/{id:guid}"); }
    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        var result = service.AlternativeGet(Route<Guid>("partId"), Route<Guid>("id"), HttpContext);
        await Send.OkAsync(result, ct);
    }
}

public sealed class AlternativeCreateEndpoint(PartSetupService service) : Endpoint<AlternativeSave, AlternativeDto>
{
    public override void Configure() { Post("/api/v1/inventory/parts/{partId:guid}/alternatives"); }
    public override async Task HandleAsync(AlternativeSave request, CancellationToken ct)
    {
        var result = await service.AlternativeSave(Route<Guid>("partId"), null, request, HttpContext, ct);
        HttpContext.Response.Headers.Location = HttpContext.Request.Path.Value + "/" + result.Id;
        await Send.ResponseAsync(result, 201, ct);
    }
}

public sealed class AlternativeUpdateEndpoint(PartSetupService service) : Endpoint<AlternativeSave, AlternativeDto>
{
    public override void Configure() { Put("/api/v1/inventory/parts/{partId:guid}/alternatives/{id:guid}"); }
    public override async Task HandleAsync(AlternativeSave request, CancellationToken ct)
    {
        var result = await service.AlternativeSave(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct);
        await Send.OkAsync(result, ct);
    }
}

