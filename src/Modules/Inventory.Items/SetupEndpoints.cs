using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items.Endpoints;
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

