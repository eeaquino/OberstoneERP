using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed class ItemRevisionChangeExecution : SetupEntity
{
    public Guid ChangeId { get; set; }
    public Guid OperationId { get; set; }
    public Guid CorrelationId { get; set; }
    public Guid LineId { get; set; }
    public Guid TargetId { get; set; }
    public Guid? PartId { get; set; }
    public long RequiredPartVersion { get; set; }
    public long ExpectedVersion { get; set; }
    public long ApprovedChangeVersion { get; set; }
    public string ApprovedPayloadDigest { get; set; } = "";
    public string CommandDigest { get; set; } = "";
    public string ApprovalBindingDigest { get; set; } = "";
    public string RequestJson { get; set; } = "{}";
    public string CommandJson { get; set; } = "{}";
    public string Status { get; set; } = "WaitingForReferences";
    public int Attempts { get; set; }
    public long? ResultVersion { get; set; }
    public string? ErrorCode { get; set; }
    public string? Message { get; set; }
}
public sealed record RevisionChangeOperationDto(Guid Id,long Version,Guid ChangeId,Guid OperationId,Guid LineId,Guid TargetId,Guid? PartId,long ExpectedVersion,long RequiredPartVersion,string Status,int Attempts,long? ResultVersion,string? ErrorCode,string? Message,string RetryMode);
public sealed class ItemsEngineeringChangeRequestHandler(IModuleStore<InventoryItemsModule> store):IIntegrationEventHandler<ChangeImplementationRequestedV2>
{
    public Task HandleAsync(ChangeImplementationRequestedV2 m,CancellationToken ct=default)
    {
        ChangeExecutionProtocolV2.Validate(m);
        return new PartSetupService(store,new StoredItemsActor(m.TenantId,m.CompanyId,m.RequestedBy)).ApplyEngineeringChangeRequest(m,ct);
    }
}
public sealed partial class PartSetupService
{
    private IQueryable<ItemRevisionChangeExecution> RevisionChangeOperations=>store.Query<ItemRevisionChangeExecution>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private static RevisionChangeOperationDto ChangeExecutionDto(ItemRevisionChangeExecution op)=>new(op.Id,op.Version,op.ChangeId,op.OperationId,op.LineId,op.TargetId,op.PartId,op.ExpectedVersion,op.RequiredPartVersion,op.Status,op.Attempts,op.ResultVersion,op.ErrorCode,op.Message,"Explicit permissioned owner retry; no scheduler is registered");
    private static string ApprovalBinding(ChangeImplementationRequestedV2 m)=>ChangeExecutionProtocolV2.AuthorityDigest(m);
    internal Task ApplyEngineeringChangeRequest(ChangeImplementationRequestedV2 m,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        ChangeExecutionProtocolV2.Validate(m);GuardActivationSelection();var binding=ApprovalBinding(m);
        foreach(var command in m.Commands.Where(x=>x.Owner=="Inventory.Items"&&x.Kind=="PartRevision"))
        {
            var digest=ChangeExecutionProtocolV2.CommandDigest(m.TenantId,m.CompanyId,m.Id,command);var op=RevisionChangeOperations.SingleOrDefault(x=>x.OperationId==m.OperationId&&x.LineId==command.LineId);
            if(op!=null)
            {
                if(op.ChangeId!=m.Id||op.ApprovedChangeVersion!=m.ApprovedChangeVersion||op.ApprovedPayloadDigest!=m.ApprovedPayloadDigest||op.CommandDigest!=digest||op.ApprovalBindingDigest!=binding)throw new InvalidOperationException("Approved ECO operation/line identity cannot change its immutable command or captured authorization.");
            }
            else
            {
                var revision=Scoped<ItemRevision>().SingleOrDefault(x=>x.CompanyId==scope.CompanyId&&x.Id==command.TargetId);var part=revision==null?null:Parts.SingleOrDefault(x=>x.Id==revision.ItemId);
                op=new ItemRevisionChangeExecution{ChangeId=m.Id,OperationId=m.OperationId,CorrelationId=m.CorrelationId!.Value,LineId=command.LineId,TargetId=command.TargetId,PartId=part?.Id,RequiredPartVersion=part?.Version??0,ExpectedVersion=command.ExpectedVersion,ApprovedChangeVersion=m.ApprovedChangeVersion,ApprovedPayloadDigest=m.ApprovedPayloadDigest,CommandDigest=digest,ApprovalBindingDigest=binding,RequestJson=JsonSerializer.Serialize(m),CommandJson=JsonSerializer.Serialize(command)};Api.NewEntity(op,scope);store.Add(op);
            }
            await AdvanceRevisionChange(op,token);await PublishRevisionChangeConfirmation(op,token);
        }
        await store.SaveChangesAsync(token);return true;
    },ct);
    private async Task AdvanceRevisionChange(ItemRevisionChangeExecution op,CancellationToken ct)
    {
        if(op.Status!="WaitingForReferences")return;
        var request=JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(op.RequestJson)??throw new InvalidOperationException("Missing approved envelope.");ChangeExecutionProtocolV2.Validate(request);var command=JsonSerializer.Deserialize<ChangeCommandV2>(op.CommandJson)??throw new InvalidOperationException("Missing approved command.");
        if(op.ApprovalBindingDigest!=ApprovalBinding(request)||op.CommandDigest!=ChangeExecutionProtocolV2.CommandDigest(op.TenantId,op.CompanyId,op.ChangeId,command)||command.LineId!=op.LineId||command.TargetId!=op.TargetId||command.ExpectedVersion!=op.ExpectedVersion||command.Owner!="Inventory.Items"||command.Kind!="PartRevision")throw new InvalidOperationException("Stored approval/command binding is invalid.");
        op.Attempts++;op.ErrorCode=null;op.Message=null;
        var actor = new StoredItemsActor(op.TenantId, op.CompanyId, request.RequestedBy);
        var owner = new PartSetupService(store, actor);
        if(DateTimeOffset.UtcNow>=request.Deadline){op.Status="TimedOut";op.ErrorCode="ChangeDeadlineExpired";op.Message="Approved execution deadline expired.";}
        else
        {
            var revision=owner.Scoped<ItemRevision>().SingleOrDefault(x=>x.CompanyId==op.CompanyId&&x.Id==op.TargetId);var part=revision==null?null:owner.Parts.SingleOrDefault(x=>x.Id==revision.ItemId);
            if(revision==null||part==null){op.Status="Rejected";op.ErrorCode="TargetNotFound";op.Message="Approved target does not exist in the owner scope.";}
            else if(revision.Version!=op.ExpectedVersion||part.Version!=op.RequiredPartVersion){op.Status="Rejected";op.ErrorCode="VersionConflict";op.Message="Captured target/parent version changed; a new approved ECO command is required.";}
            else
            {
                var mutationStarted=false;
                try
                {
                    var action = command.Action switch
                    {
                        EngineeringChangeActionV2.Release => RevisionAction.Release,
                        EngineeringChangeActionV2.Obsolete => RevisionAction.Obsolete,
                        _ => throw new ApiException(422, "UnsupportedOwnerAction", "Only typed PartRevision Release/Obsolete commands are supported.")
                    };
                    var result = await new PartRevisionLifecycle(store, actor, owner)
                        .TransitionAsync(part, revision, action, command.Reason, ct, () => mutationStarted = true);
                    op.Status = "Succeeded";
                    op.ResultVersion = result.Version;
                }
                catch(ApiException error) when(!mutationStarted)
                {
                    // Core validation errors occur before mutation. Unexpected/store/outbox exceptions propagate and roll back the entire owner transaction.
                    op.Status=error.Code=="ReferenceNotReady"?"WaitingForReferences":"Rejected";op.ErrorCode=error.Code;op.Message=error.Message;
                }
            }
        }
        Api.Changed(op,scope);
    }
    private Task PublishRevisionChangeConfirmation(ItemRevisionChangeExecution op,CancellationToken ct)
    {
        var command=JsonSerializer.Deserialize<ChangeCommandV2>(op.CommandJson)!;
        return store.PublishAsync(new ItemChangeImplementationConfirmedV2{TenantId=op.TenantId,CompanyId=op.CompanyId,Id=op.ChangeId,Version=op.Version,CorrelationId=op.CorrelationId,OperationId=op.OperationId,ApprovedChangeVersion=op.ApprovedChangeVersion,ApprovedPayloadDigest=op.ApprovedPayloadDigest,LineId=op.LineId,Owner="Inventory.Items",Kind="PartRevision",TargetId=op.TargetId,ExpectedVersion=op.ExpectedVersion,Action=command.Action,CommandDigest=op.CommandDigest,AuthorityDigest=op.ApprovalBindingDigest,Status=Enum.Parse<ChangeExecutionStatusV2>(op.Status),ResultTargetId=op.Status=="Succeeded"?op.TargetId:null,ResultVersion=op.ResultVersion,TargetOperationId=op.Id,ErrorCode=op.ErrorCode,Message=op.Message},ct);
    }
    public RevisionChangeOperationDto GetRevisionChangeOperation(Guid id,HttpContext context)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var op=RevisionChangeOperations.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"OperationNotFound","Revision change operation not found.");Api.SetEtag(context,op.Version);return ChangeExecutionDto(op);
    }
    public Task<RevisionChangeOperationDto> RetryRevisionChangeOperation(Guid id,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        var op=RevisionChangeOperations.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"OperationNotFound","Revision change operation not found.");var command=JsonSerializer.Deserialize<ChangeCommandV2>(op.CommandJson)!;Api.RequirePermission(scope,ChangeExecutionProtocolV2.RequiredPermission(command));var request=JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(op.RequestJson)!;
        if(request.RequestedBy!=scope.UserId&&!scope.HasPermission("Inventory.Items.RevisionChange.Manage"))throw new ApiException(403,"OperationActorMismatch","Only requester or revision-change manager can retry.");Api.RequireVersion(context,op.Version);GuardActivationSelection();await AdvanceRevisionChange(op,token);await PublishRevisionChangeConfirmation(op,token);await store.SaveChangesAsync(token);Api.SetEtag(context,op.Version);return ChangeExecutionDto(op);
    },ct);
}
public sealed class RevisionChangeOperationGetEndpoint(PartSetupService service):Endpoint<ListRequest,RevisionChangeOperationDto>
{
    public override void Configure()=>Get("/api/v1/inventory/revision-change-operations/{id:guid}");
    public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.GetRevisionChangeOperation(Route<Guid>("id"),HttpContext),ct);
}
public sealed class RevisionChangeOperationRetryEndpoint(PartSetupService service):Endpoint<ActionSave,RevisionChangeOperationDto>
{
    public override void Configure()=>Post("/api/v1/inventory/revision-change-operations/{id:guid}/retry");
    public override async Task HandleAsync(ActionSave request,CancellationToken ct)
    {
        var result=await service.RetryRevisionChangeOperation(Route<Guid>("id"),HttpContext,ct);await Send.ResponseAsync(result,result.Status=="WaitingForReferences"?202:result.ErrorCode=="VersionConflict"?412:200,ct);
    }
}
