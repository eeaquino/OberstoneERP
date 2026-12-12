using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed class EngineeringMethodChangeImplementationHandler(IModuleStore<EngineeringModule> store,TimeProvider? timeProvider=null):IIntegrationEventHandler<ChangeImplementationRequestedV2>
{
 public Task HandleAsync(ChangeImplementationRequestedV2 m,CancellationToken ct=default)
 {
  ChangeExecutionProtocolV2.Validate(m);
  return store.WriteAsync(async token=>
  {
   var change=store.Query<EngineeringChange>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.Id==m.Id)??throw new InvalidOperationException("Engineering execution requires its persisted originating ECO.");
   var operation=store.Query<EngineeringOperation>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.Id==m.OperationId&&x.TargetId==m.Id&&x.CorrelationId==m.CorrelationId)??throw new InvalidOperationException("ECO operation/correlation mismatch.");
   if(change.OperationId!=operation.Id||change.ApprovedVersion!=m.ApprovedChangeVersion||change.ApprovedPayloadDigest!=m.ApprovedPayloadDigest||change.ApprovedBy!=m.ApprovedBy||change.ApprovedAt!=m.ApprovedAt||change.ApprovedPayloadDigest!=ChangeExecutionProtocolV2.Digest(change.TenantId,change.CompanyId,change.Id,EngineeringSetupService.Commands(change))||!JsonSerializer.Deserialize<string[]>(change.CapturedPermissionsJson)!.SequenceEqual(m.CapturedPermissions))throw new InvalidOperationException("Publisher approval/permission evidence does not match persisted local approval.");
   var authority=store.Query<EngineeringChangeAuthority>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.ChangeId==m.Id&&x.CorrelationId==m.CorrelationId&&x.RequestVersion==m.Version)??throw new InvalidOperationException("Request has no persisted authenticated sender authority.");var captured=JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(authority.RequestJson)!;
   if(captured.RequestedBy!=m.RequestedBy||captured.Deadline!=m.Deadline||captured.OperationId!=m.OperationId||captured.ApprovedChangeVersion!=m.ApprovedChangeVersion||captured.ApprovedPayloadDigest!=m.ApprovedPayloadDigest||captured.ApprovedBy!=m.ApprovedBy||captured.ApprovedAt!=m.ApprovedAt)throw new InvalidOperationException("Request audit/deadline differs from server-captured authority.");
   var service=new EngineeringSetupService(store,new EngineeringActorContext(authority.TenantId,authority.CompanyId,captured.RequestedBy,"VerifiedApprovedEcoV2"));
   foreach(var command in m.Commands.Where(x=>x.Owner==ChangeExecutionProtocolV2.Publisher))
   {
    var digest=ChangeExecutionProtocolV2.CommandDigest(m.TenantId,m.CompanyId,m.Id,command);var execution=store.Query<EngineeringChangeExecution>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.ChangeId==m.Id&&x.CorrelationId==m.CorrelationId&&x.LineId==command.LineId);
    if(execution!=null&&(execution.CommandDigest!=digest||ChangeExecutionProtocolV2.AuthorityDigest(JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(execution.RequestJson)!)!=ChangeExecutionProtocolV2.AuthorityDigest(m)))throw new InvalidOperationException("An executed line cannot change canonical approved payload or immutable delegation on retry.");
    if(execution!=null)
    {
     var prior=JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(execution.RequestJson)!;
     if(execution.Status=="Succeeded"||m.Version<=prior.Version){await service.ReplayExecutionConfirmation(execution,m.EventId,token);continue;}
     if(execution.TargetOperationId.HasValue)
     {
      // Explicit retry of the same pending owner-local saga, never a second target mutation.
      execution.RequestJson=JsonSerializer.Serialize(m);var targetOperation=service.Find<EngineeringOperation>(execution.TargetOperationId.Value);var target=service.Find<ManufacturingMethodVersion>(command.TargetId);targetOperation.Deadline=m.Deadline;targetOperation.Attempts++;targetOperation.Version++;await service.Advance(target,targetOperation,token);await service.RecordMethodExecution(execution,m,command,target,targetOperation,token);continue;
     }
    }
    if(execution==null){execution=new EngineeringChangeExecution{ChangeId=m.Id,CorrelationId=m.CorrelationId!.Value,LineId=command.LineId,TargetId=command.TargetId,CommandDigest=digest};service.AuditNew(execution);store.Add(execution);}execution.RequestJson=JsonSerializer.Serialize(m);
    if((timeProvider??TimeProvider.System).GetUtcNow()>=m.Deadline){await service.RecordExecution(execution,m,command,ChangeExecutionStatusV2.TimedOut,null,null,"ChangeDeadlineExpired","Approved command deadline expired.",token);continue;}
    try
    {
     var target=service.Find<ManufacturingMethodVersion>(command.TargetId);if(target.Version!=command.ExpectedVersion)throw new ApiException(409,"TargetVersionChanged","Actual method version does not match the approved command.");
     if(command.Action==EngineeringChangeActionV2.Obsolete){await service.ObsoleteMethodCore(target,command.Reason!,m.EventId,token);await service.RecordExecution(execution,m,command,ChangeExecutionStatusV2.Succeeded,target,null,null,null,token);}
     else if(command.Action==EngineeringChangeActionV2.Release){var targetOperation=await service.RequestMethodReleaseCore(target,token);execution.TargetOperationId=targetOperation.Id;await service.RecordMethodExecution(execution,m,command,target,targetOperation,token);}
     else throw new ApiException(422,"UnsupportedChangeAction","Method supports only Release and Obsolete.");
    }
    catch(ApiException e){await service.RecordExecution(execution,m,command,ChangeExecutionStatusV2.Rejected,null,null,e.Code,e.Message,token);}
    // One rejected owner line does not skip independently approved lines.
   }
   await store.SaveChangesAsync(token);return true;
  },ct);
 }
}
public sealed partial class EngineeringSetupService
{
 internal async Task RecordExecution(EngineeringChangeExecution execution,ChangeImplementationRequestedV2 request,ChangeCommandV2 command,ChangeExecutionStatusV2 status,ManufacturingMethodVersion? result,EngineeringOperation? targetOperation,string? error,string? message,CancellationToken ct)
 {
  if(status==ChangeExecutionStatusV2.Succeeded&&(result==null||result.Id!=command.TargetId||result.Version<=command.ExpectedVersion||command.Action==EngineeringChangeActionV2.Release&&result.Status!="Released"||command.Action==EngineeringChangeActionV2.Obsolete&&result.Status!="Obsolete"))throw new InvalidOperationException("Success requires the actual committed domain transition, not an audit/version-only mutation.");
  var confirmation=new ChangeImplementationConfirmedV2{TenantId=request.TenantId,CompanyId=request.CompanyId,Id=request.Id,Version=request.Version,CorrelationId=request.CorrelationId,CausationId=request.EventId,OperationId=request.OperationId,ApprovedChangeVersion=request.ApprovedChangeVersion,ApprovedPayloadDigest=request.ApprovedPayloadDigest,LineId=command.LineId,Owner=command.Owner,Kind=command.Kind,TargetId=command.TargetId,ExpectedVersion=command.ExpectedVersion,Action=command.Action,CommandDigest=execution.CommandDigest,AuthorityDigest=ChangeExecutionProtocolV2.AuthorityDigest(request),Status=status,ResultTargetId=status==ChangeExecutionStatusV2.Succeeded?result!.Id:null,ResultVersion=status==ChangeExecutionStatusV2.Succeeded?result!.Version:null,TargetOperationId=targetOperation?.Id??execution.TargetOperationId,ErrorCode=error,Message=message};
  execution.Status=status.ToString();execution.ConfirmationJson=JsonSerializer.Serialize(confirmation);AuditChanged(execution);await store.PublishAsync(confirmation,ct);
 }
 internal Task ReplayExecutionConfirmation(EngineeringChangeExecution execution,Guid cause,CancellationToken ct)
 {
  if(execution.ConfirmationJson==null)throw new InvalidOperationException("Execution receipt lacks durable result.");var result=JsonSerializer.Deserialize<ChangeImplementationConfirmedV2>(execution.ConfirmationJson)!;return store.PublishAsync(result with{EventId=Guid.CreateVersion7(),Timestamp=DateTimeOffset.UtcNow,CausationId=cause},ct);
 }
 internal Task RecordMethodExecution(EngineeringChangeExecution execution,ChangeImplementationRequestedV2 request,ChangeCommandV2 command,ManufacturingMethodVersion target,EngineeringOperation operation,CancellationToken ct)
 {
  var state=operation.Status switch{"Succeeded"=>ChangeExecutionStatusV2.Succeeded,"Rejected"=>ChangeExecutionStatusV2.Rejected,"TimedOut"=>ChangeExecutionStatusV2.TimedOut,"Failed"=>ChangeExecutionStatusV2.Failed,_=>ChangeExecutionStatusV2.WaitingForReferences};return RecordExecution(execution,request,command,state,state==ChangeExecutionStatusV2.Succeeded?target:null,operation,state==ChangeExecutionStatusV2.Rejected?"MethodReleaseRejected":state==ChangeExecutionStatusV2.TimedOut?"MethodReleaseTimedOut":null,operation.Status=="Succeeded"?null:operation.IssuesJson,ct);
 }
 internal async Task CompleteMethodExecutions(ManufacturingMethodVersion target,EngineeringOperation operation,CancellationToken ct)
 {
  if(operation.Status is "Pending" or "WaitingForReferences")return;var executions=Rows<EngineeringChangeExecution>().Where(x=>x.TargetOperationId==operation.Id&&x.Status!="Succeeded").ToArray();foreach(var execution in executions){var request=JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(execution.RequestJson)!;var command=request.Commands.Single(x=>x.LineId==execution.LineId);await RecordMethodExecution(execution,request,command,target,operation,ct);}
 }
}
// Concrete publisher-owned ack adapters call this common coordinator; never accept a claimed foreign Owner on Engineering's ack topic.
public sealed class EngineeringChangeConfirmationHandler(IModuleStore<EngineeringModule> store):IIntegrationEventHandler<ChangeImplementationConfirmedV2>
{public Task HandleAsync(ChangeImplementationConfirmedV2 m,CancellationToken ct=default)=>EngineeringChangeCoordinator.Apply(store,m,"Manufacturing.Engineering",ct);}
public static class EngineeringChangeCoordinator
{
 public static Task Apply(IModuleStore<EngineeringModule> store,ChangeImplementationConfirmedV2 m,string publisherOwner,CancellationToken ct=default)=>store.WriteAsync(async token=>
 {
  if(m.Owner!=publisherOwner||m.EventId==Guid.Empty||m.TenantId==Guid.Empty||m.CompanyId==Guid.Empty||m.Id==Guid.Empty||m.Version<=0||m.CorrelationId==null||m.OperationId==Guid.Empty||m.LineId==Guid.Empty||m.ExpectedVersion<=0||!Enum.IsDefined(m.Status))throw new ArgumentException("Invalid publisher-owned confirmation identity/status.");
  var receiptName="Engineering.ChangeConfirmationV2."+publisherOwner;if(store.Query<EngineeringReceipt>().Any(x=>x.EventId==m.EventId&&x.Handler==receiptName))return false;
  var op=store.Query<EngineeringOperation>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.Id==m.OperationId&&x.CorrelationId==m.CorrelationId&&x.TargetId==m.Id&&x.Kind=="ChangeImplementation")??throw new InvalidOperationException("Unknown exact implementation operation/correlation.");
  var change=store.Query<EngineeringChange>().Single(x=>x.Id==m.Id&&x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId);var command=EngineeringSetupService.Commands(change).SingleOrDefault(x=>x.LineId==m.LineId)??throw new InvalidOperationException("Unknown stable approved line.");
  if(change.ApprovedVersion!=m.ApprovedChangeVersion||change.ApprovedPayloadDigest!=m.ApprovedPayloadDigest||command.Owner!=publisherOwner||command.Kind!=m.Kind||command.TargetId!=m.TargetId||command.ExpectedVersion!=m.ExpectedVersion||command.Action!=m.Action||m.CommandDigest!=ChangeExecutionProtocolV2.CommandDigest(m.TenantId,m.CompanyId,m.Id,command))throw new InvalidOperationException("Confirmation differs from the exact immutable approved command.");
  var authority=store.Query<EngineeringChangeAuthority>().Where(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.ChangeId==m.Id&&x.CorrelationId==m.CorrelationId).OrderBy(x=>x.RequestVersion).FirstOrDefault()??throw new InvalidOperationException("Confirmation has no original captured delegation.");if(m.AuthorityDigest!=ChangeExecutionProtocolV2.AuthorityDigest(JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(authority.RequestJson)!))throw new InvalidOperationException("Confirmation changes the original delegation authority.");
  if(m.Status==ChangeExecutionStatusV2.Succeeded&&(m.ResultTargetId!=m.TargetId||m.ResultVersion==null||m.ResultVersion<=m.ExpectedVersion))throw new ArgumentException("Success needs exact target and strictly newer actual result version.");
  if(publisherOwner==ChangeExecutionProtocolV2.Publisher&&m.Status==ChangeExecutionStatusV2.Succeeded)
  {
   var execution=store.Query<EngineeringChangeExecution>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.ChangeId==m.Id&&x.CorrelationId==m.CorrelationId&&x.LineId==m.LineId)??throw new InvalidOperationException("Method success has no actual local execution receipt.");var actual=execution.ConfirmationJson==null?null:JsonSerializer.Deserialize<ChangeImplementationConfirmedV2>(execution.ConfirmationJson);if(execution.Status!="Succeeded"||actual==null||actual.ResultVersion!=m.ResultVersion||actual.ResultTargetId!=m.ResultTargetId||execution.CommandDigest!=m.CommandDigest)throw new InvalidOperationException("Method success differs from actual persisted domain execution result.");
  }
  var confirmations=JsonSerializer.Deserialize<ChangeImplementationConfirmedV2[]>(change.ConfirmationsJson)!.ToList();var existing=confirmations.SingleOrDefault(x=>x.LineId==m.LineId);if(existing?.Status!=ChangeExecutionStatusV2.Succeeded&&(existing==null||existing.Status!=m.Status||existing.ResultVersion!=m.ResultVersion||existing.TargetOperationId!=m.TargetOperationId||existing.ErrorCode!=m.ErrorCode))
  {
   confirmations.RemoveAll(x=>x.LineId==m.LineId);confirmations.Add(m);change.ConfirmationsJson=JsonSerializer.Serialize(confirmations);change.Version++;change.ModifiedAt=DateTimeOffset.UtcNow;op.Version++;op.ModifiedAt=DateTimeOffset.UtcNow;op.EvidenceJson=JsonSerializer.Serialize(confirmations.Select(x=>new EvidenceV1(x.Kind,x.TargetId,x.ExpectedVersion,x.ResultVersion??0,x.Timestamp)));op.IssuesJson=JsonSerializer.Serialize(confirmations.Where(x=>x.Status is ChangeExecutionStatusV2.Rejected or ChangeExecutionStatusV2.Failed or ChangeExecutionStatusV2.TimedOut).Select(x=>new ValidationIssue($"Commands[{x.LineId}]",x.ErrorCode??"ImplementationRejected",x.Message??"Owner rejected implementation.")));
   if(EngineeringSetupService.Commands(change).All(x=>confirmations.Any(c=>c.LineId==x.LineId&&c.Status==ChangeExecutionStatusV2.Succeeded))){change.Status="Implemented";op.Status="Succeeded";}else op.Status=confirmations.Any(x=>x.Status==ChangeExecutionStatusV2.Rejected)?"Rejected":confirmations.Any(x=>x.Status==ChangeExecutionStatusV2.Failed)?"Failed":confirmations.Any(x=>x.Status==ChangeExecutionStatusV2.TimedOut)?"TimedOut":"WaitingForReferences";
  }
  store.Add(new EngineeringReceipt{Id=Guid.CreateVersion7(),TenantId=m.TenantId,CompanyId=m.CompanyId,EventId=m.EventId,Handler=receiptName,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow});await store.SaveChangesAsync(token);return true;
 },ct);
}
