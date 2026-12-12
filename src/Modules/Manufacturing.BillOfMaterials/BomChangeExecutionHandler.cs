using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;

public sealed class BomChangeExecutionReceipt : SetupEntity
{
 public Guid ChangeId {get;set;}
 public Guid EngineeringOperationId {get;set;}
 public Guid CorrelationId {get;set;}
 public Guid LineId {get;set;}
 public Guid TargetId {get;set;}
 public long ExpectedVersion {get;set;}
 public long ApprovedChangeVersion {get;set;}
 public string ApprovedPayloadDigest {get;set;}="";
 public string CommandDigest {get;set;}="";
 public string AuthorityDigest {get;set;}="";
 public string Action {get;set;}="";
 public string Status {get;set;}="Pending";
 public Guid? TargetOperationId {get;set;}
 public long? ResultVersion {get;set;}
 public string? ErrorCode {get;set;}
 public string? Message {get;set;}
}
/// <summary>Only typed approved V2 commands execute owner actions. Legacy ID-only V1 has no handler.</summary>
public sealed class BomChangeExecutionHandler(IModuleStore<BillOfMaterialsModule> store) : IIntegrationEventHandler<ChangeImplementationRequestedV2>
{
 public async Task HandleAsync(ChangeImplementationRequestedV2 m,CancellationToken ct=default)
 {
  // Trust is bounded to the publisher-owned immutable envelope and server-captured action permissions.
  // Invalid provenance/digest/permission envelopes poison rather than manufacture an authorized acknowledgement.
  ChangeExecutionProtocolV2.Validate(m);
  if(m.ApprovedChangeVersion>m.Version)throw new ArgumentException("Approval version cannot exceed current change version.");
  var authorityDigest=ChangeExecutionProtocolV2.AuthorityDigest(m);
  foreach(var command in m.Commands.Where(x=>x.Owner=="Manufacturing.BillOfMaterials"))
  {
   await store.WriteAsync(async token=>
   {
    var digest=ChangeExecutionProtocolV2.CommandDigest(m.TenantId,m.CompanyId,m.Id,command);
    var receipt=store.Query<BomChangeExecutionReceipt>().SingleOrDefault(x=>x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&x.ChangeId==m.Id&&x.EngineeringOperationId==m.OperationId&&x.LineId==command.LineId);
    if(receipt!=null&&(receipt.CorrelationId!=m.CorrelationId||receipt.ApprovedChangeVersion!=m.ApprovedChangeVersion||receipt.ApprovedPayloadDigest!=m.ApprovedPayloadDigest||receipt.CommandDigest!=digest||receipt.AuthorityDigest!=authorityDigest))
    {
     await Confirm(m,command,digest,ChangeExecutionStatusV2.Rejected,null,null,"ExecutionPayloadConflict","Approved command differs from the persisted owner execution identity.",token);return false;
    }
    if(receipt!=null&&receipt.Status!="Pending")
    {
     await ConfirmReceipt(m,command,receipt,token);return false;
    }
    var now=DateTimeOffset.UtcNow;
    if(receipt==null)
    {
     receipt=new(){Id=Guid.CreateVersion7(),TenantId=m.TenantId,CompanyId=m.CompanyId,CreatedAt=now,ModifiedAt=now,CreatedBy=m.RequestedBy,ModifiedBy=m.RequestedBy,ChangeId=m.Id,EngineeringOperationId=m.OperationId,CorrelationId=m.CorrelationId!.Value,LineId=command.LineId,TargetId=command.TargetId,ExpectedVersion=command.ExpectedVersion,ApprovedChangeVersion=m.ApprovedChangeVersion,ApprovedPayloadDigest=m.ApprovedPayloadDigest,CommandDigest=digest,AuthorityDigest=authorityDigest,Action=command.Action.ToString()};store.Add(receipt);
    }
    else {receipt.Version++;receipt.ModifiedAt=now;}
    if(now>=m.Deadline){receipt.Status="TimedOut";receipt.ErrorCode="ExecutionDeadlineExpired";receipt.Message="Approved implementation deadline expired before an owner effect.";}
    else
    {
     var authority=new BomCommandAuthority(m.TenantId,m.CompanyId,m.RequestedBy,new HashSet<string>(m.CapturedPermissions,StringComparer.Ordinal));
     var core=new BomService(store,authority);
     try
     {
      BomOwnerCommandResult result=command.Action switch
      {
       EngineeringChangeActionV2.Release=>await core.ReleaseInTransaction(command.TargetId,command.ExpectedVersion,command.Reason,token),
       EngineeringChangeActionV2.Archive=>await core.ArchiveInTransaction(command.TargetId,command.ExpectedVersion,command.Reason,token),
       _=>throw new ApiException(422,"UnsupportedOwnerAction","BOM supports Release and Archive only.")
      };
      receipt.TargetOperationId=result.OperationId;receipt.ResultVersion=result.ResultVersion;
      if(result.Status=="Succeeded"&&result.TargetId==command.TargetId&&result.ResultVersion>command.ExpectedVersion&&(command.Action!=EngineeringChangeActionV2.Release||result.HasReleasedSnapshot))
      {receipt.Status="Succeeded";receipt.ErrorCode=null;receipt.Message=null;}
      else
      {
       var issues=JsonSerializer.Deserialize<ValidationIssue[]>(result.IssuesJson)??[];
       receipt.Status=issues.Any(x=>x.Code=="ReferenceNotReady")?"Pending":"Rejected";
       receipt.ErrorCode=issues.FirstOrDefault()?.Code??"OwnerOperationNotSucceeded";
       receipt.Message=issues.FirstOrDefault()?.Message??"No successful exact-version owner effect was performed.";
      }
     }
     catch(ApiException ex){receipt.Status="Rejected";receipt.ErrorCode=ex.Code;receipt.Message=ex.Message;}
    }
    await store.SaveChangesAsync(token);await ConfirmReceipt(m,command,receipt,token);return true;
   },ct);
  }
 }
 private Task ConfirmReceipt(ChangeImplementationRequestedV2 m,ChangeCommandV2 c,BomChangeExecutionReceipt r,CancellationToken ct)=>Confirm(m,c,r.CommandDigest,r.Status switch{"Succeeded"=>ChangeExecutionStatusV2.Succeeded,"Pending"=>ChangeExecutionStatusV2.WaitingForReferences,"TimedOut"=>ChangeExecutionStatusV2.TimedOut,_=>ChangeExecutionStatusV2.Rejected},r.ResultVersion,r.TargetOperationId,r.ErrorCode,r.Message,ct);
 private Task Confirm(ChangeImplementationRequestedV2 m,ChangeCommandV2 c,string digest,ChangeExecutionStatusV2 status,long? result,Guid? targetOperation,string? error,string? message,CancellationToken ct)=>store.PublishAsync(new OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts.BomChangeImplementationConfirmedV2
 {
  TenantId=m.TenantId,CompanyId=m.CompanyId,Id=m.Id,Version=m.Version,CorrelationId=m.CorrelationId,CausationId=m.EventId,OperationId=m.OperationId,ApprovedChangeVersion=m.ApprovedChangeVersion,ApprovedPayloadDigest=m.ApprovedPayloadDigest,LineId=c.LineId,Owner=c.Owner,Kind=c.Kind,TargetId=c.TargetId,ExpectedVersion=c.ExpectedVersion,Action=c.Action,CommandDigest=digest,AuthorityDigest=ChangeExecutionProtocolV2.AuthorityDigest(m),Status=status,ResultTargetId=result.HasValue?c.TargetId:null,ResultVersion=result,TargetOperationId=targetOperation,ErrorCode=error,Message=message
 },ct);
}
