using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing;
/// <summary>Executes closed approved V2 commands through the same domain cores as HTTP. Receipt, actual mutation, owner events and acknowledgement share one owner transaction.</summary>
public sealed class RoutingChangeExecutionHandler(IModuleStore<RoutingModule> store):IIntegrationEventHandler<ChangeImplementationRequestedV2>
{
 public async Task HandleAsync(ChangeImplementationRequestedV2 m,CancellationToken ct=default)
 {
  ChangeExecutionProtocolV2.Validate(m);
  foreach(var command in m.Commands.Where(x=>x.Owner=="Manufacturing.Routing"))
  {
   await store.WriteAsync(async token=>
   {
    var digest=ChangeExecutionProtocolV2.CommandDigest(m.TenantId,m.CompanyId,m.Id,command);
    var authorityDigest=RoutingCommandAuthority.Digest(m);
    var receipt=await store.Query<RoutingChangeReceipt>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.ChangeId==m.Id&&x.ApprovedChangeVersion==m.ApprovedChangeVersion&&x.LineId==command.LineId,token);
    var ack=new RoutingChangeImplementationConfirmedV2{TenantId=m.TenantId,CompanyId=m.CompanyId,Id=m.Id,Version=m.Version,CorrelationId=m.CorrelationId,CausationId=m.EventId,OperationId=m.OperationId,ApprovedChangeVersion=m.ApprovedChangeVersion,ApprovedPayloadDigest=m.ApprovedPayloadDigest,LineId=command.LineId,Owner=command.Owner,Kind=command.Kind,TargetId=command.TargetId,ExpectedVersion=command.ExpectedVersion,Action=command.Action,CommandDigest=digest,AuthorityDigest=authorityDigest,Status=ChangeExecutionStatusV2.Rejected};
    if(receipt!=null&&(receipt.CommandDigest!=digest||receipt.ApprovedPayloadDigest!=m.ApprovedPayloadDigest))
    {await store.PublishAsync(ack with{ErrorCode="ReceiptDigestConflict",Message="Approved line identity was reused with different content."},token);return false;}
    if(receipt!=null&&receipt.AuthorityDigest!=authorityDigest)
    {await store.PublishAsync(ack with{ErrorCode="ReceiptAuthorityConflict",Message="Approved authority, coordinator operation, correlation or deadline changed for the persisted line."},token);return false;}
    if(receipt!=null)
    {
     _=RoutingCommandAuthority.FromReceipt(receipt);
     var previous=JsonSerializer.Deserialize<RoutingChangeImplementationConfirmedV2>(receipt.ResultJson)!;
     if(previous.Status!=ChangeExecutionStatusV2.WaitingForReferences)
     {await store.PublishAsync(previous with{EventId=Guid.CreateVersion7(),Timestamp=DateTimeOffset.UtcNow,CausationId=m.EventId},token);return true;}
    }
    if(receipt==null){receipt=new(){Id=Guid.CreateVersion7(),TenantId=m.TenantId,CompanyId=m.CompanyId,CreatedAt=DateTimeOffset.UtcNow,ChangeId=m.Id,ApprovedChangeVersion=m.ApprovedChangeVersion,LineId=command.LineId,CommandDigest=digest,ApprovedPayloadDigest=m.ApprovedPayloadDigest,AuthorityDigest=authorityDigest,ApprovedRequestJson=JsonSerializer.Serialize(m)};receipt.CreatedBy=m.ApprovedBy;store.Add(receipt);}else receipt.Version++;
    receipt.ModifiedAt=DateTimeOffset.UtcNow;receipt.ModifiedBy=m.ApprovedBy;
    // Persist the verified immutable approval inside this transaction before reconstructing owner command authority.
    await store.SaveChangesAsync(token);
    if(m.Deadline<=DateTimeOffset.UtcNow)ack=ack with{Status=ChangeExecutionStatusV2.TimedOut,ErrorCode="DeadlineExpired",Message="Approved command deadline expired before execution."};
    else
    {
     var authority=RoutingCommandAuthority.FromReceipt(receipt);
     var service=new RoutingService(store,authority);
     try
     {
      // Protocol validation already rejects unsupported owner/kind/action and missing captured permission.
      var result=command.Action switch
      {
       EngineeringChangeActionV2.Release=>await service.ReleaseCore(command.TargetId,command.ExpectedVersion,authority,token),
       EngineeringChangeActionV2.Archive=>await service.ArchiveCore(command.TargetId,command.ExpectedVersion,authority,token),
       _=>throw new ApiException(422,"UnsupportedChangeAction","Routing only supports release or archive.")
      };
      ack=ack with{Status=ChangeExecutionStatusV2.Succeeded,ResultTargetId=result.Id,ResultVersion=result.Version};
     }
     catch(ApiException e) when(e.Status<500)
     {
      var waiting=e.Code=="RoutingNotReady"&&JsonSerializer.Deserialize<ValidationResult>(e.Message)?.Issues.Any(x=>x.Code=="ReferenceNotReady")==true;
      ack=ack with{Status=waiting?ChangeExecutionStatusV2.WaitingForReferences:ChangeExecutionStatusV2.Rejected,ErrorCode=e.Code,Message=e.Message};
     }
    }
    receipt.ResultJson=JsonSerializer.Serialize(ack);receipt.ModifiedAt=DateTimeOffset.UtcNow;
    await store.PublishAsync(ack,token);await store.SaveChangesAsync(token);return true;
   },ct);
  }
 }
}
