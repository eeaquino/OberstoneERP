using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed class ActivationOperationCreateEndpoint(PartSetupService service):Endpoint<ActivationOperationRequest,ActivationOperationDto>
{
    public override void Configure()=>Post("/api/v1/inventory/parts/{partId:guid}/activation-operations");
    public override async Task HandleAsync(ActivationOperationRequest request,CancellationToken ct)
    {
        var result=await service.RequestActivation(Route<Guid>("partId"),request,HttpContext,ct);HttpContext.Response.Headers.Location=$"/api/v1/inventory/parts/{result.PartId}/activation-operations/{result.Id}";HttpContext.Response.Headers["Retry-After"]="5";await Send.ResponseAsync(result,202,ct);
    }
}
public sealed class ActivationOperationGetEndpoint(PartSetupService service):Endpoint<ListRequest,ActivationOperationDto>
{
    public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/activation-operations/{id:guid}");
    public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.GetActivationOperation(Route<Guid>("partId"),Route<Guid>("id"),HttpContext),ct);
}
public sealed class ActivationOperationListEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<ActivationOperationDto>>
{
    public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/activation-operations");
    public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.ListActivationOperations(Route<Guid>("partId"),request),ct);
}
public sealed class ActivationOperationRetryEndpoint(PartSetupService service):Endpoint<ActionSave,ActivationOperationDto>
{
    public override void Configure()=>Post("/api/v1/inventory/parts/{partId:guid}/activation-operations/{id:guid}/retry");
    public override async Task HandleAsync(ActionSave request,CancellationToken ct)
    {
        var result=await service.RetryActivation(Route<Guid>("partId"),Route<Guid>("id"),HttpContext,ct);HttpContext.Response.Headers["Retry-After"]="5";await Send.ResponseAsync(result,result.Status=="Superseded"?412:result.Status is "Pending" or "WaitingForReferences"?202:200,ct);
    }
}
public sealed class ActivationOperationCancelEndpoint(PartSetupService service):Endpoint<ActionSave,ActivationOperationDto>
{
    public override void Configure()=>Post("/api/v1/inventory/parts/{partId:guid}/activation-operations/{id:guid}/cancel");
    public override async Task HandleAsync(ActionSave request,CancellationToken ct)=>await Send.OkAsync(await service.CancelActivation(Route<Guid>("partId"),Route<Guid>("id"),request,HttpContext,ct),ct);
}
