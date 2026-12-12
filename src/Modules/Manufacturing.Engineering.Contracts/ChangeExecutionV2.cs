using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
public enum EngineeringChangeActionV2 { Release=0, Obsolete=1, Archive=2 }
public enum ChangeExecutionStatusV2 { WaitingForReferences=0, Succeeded=1, Rejected=2, Failed=3, TimedOut=4 }
/// <summary>Closed owner action, never arbitrary patch data. Stable LineId survives retries.</summary>
public sealed record ChangeCommandV2(Guid LineId,string Owner,string Kind,Guid TargetId,long ExpectedVersion,EngineeringChangeActionV2 Action,string? Reason=null);
[EventName("Erp.Manufacturing.Engineering.ChangeImplementationRequested.v2")]
public sealed record ChangeImplementationRequestedV2 : EngineeringEventV1
{
 public string PublisherOwner {get;init;}=ChangeExecutionProtocolV2.Publisher;
 public required Guid OperationId {get;init;} public required long ApprovedChangeVersion {get;init;}
 public required Guid RequestedBy {get;init;} public required Guid ApprovedBy {get;init;} public required DateTimeOffset ApprovedAt {get;init;}
 public required string ApprovedPayloadDigest {get;init;} public required IReadOnlyList<string> CapturedPermissions {get;init;}
 public required IReadOnlyList<ChangeCommandV2> Commands {get;init;} public required DateTimeOffset Deadline {get;init;}
}
[EventName("Erp.Manufacturing.Engineering.ChangeImplementationConfirmed.v2")]
public record ChangeImplementationConfirmedV2 : EngineeringEventV1
{
 public required Guid OperationId {get;init;} public required long ApprovedChangeVersion {get;init;} public required string ApprovedPayloadDigest {get;init;}
 public required Guid LineId {get;init;} public required string Owner {get;init;} public required string Kind {get;init;} public required Guid TargetId {get;init;} public required long ExpectedVersion {get;init;}
 public string AuthorityDigest {get;init;}="";
 public required EngineeringChangeActionV2 Action {get;init;} public required string CommandDigest {get;init;} public required ChangeExecutionStatusV2 Status {get;init;}
 public Guid? ResultTargetId {get;init;} public long? ResultVersion {get;init;} public Guid? TargetOperationId {get;init;} public string? ErrorCode {get;init;} public string? Message {get;init;}
}
/// <summary>Publisher-owned closed authorization policy. HTTP authors cannot supply captured audit or permissions.</summary>
public static class ChangeExecutionProtocolV2
{
 public const string Publisher="Manufacturing.Engineering";
 public static string RequiredPermission(ChangeCommandV2 c)=> (c.Owner,c.Kind,c.Action) switch
 {
  ("Inventory.Items","PartRevision",EngineeringChangeActionV2.Release)=>"Inventory.Items.Revision.Release",
  ("Inventory.Items","PartRevision",EngineeringChangeActionV2.Obsolete)=>"Inventory.Items.Revision.Obsolete",
  ("Manufacturing.BillOfMaterials","Bom",EngineeringChangeActionV2.Release)=>"Manufacturing.BillOfMaterials.Release",
  ("Manufacturing.BillOfMaterials","Bom",EngineeringChangeActionV2.Archive)=>"Manufacturing.BillOfMaterials.Archive",
  ("Manufacturing.Routing","Routing",EngineeringChangeActionV2.Release)=>"manufacturing.routing.release",
  ("Manufacturing.Routing","Routing",EngineeringChangeActionV2.Archive)=>"manufacturing.routing.archive",
  ("Manufacturing.Engineering","Method",EngineeringChangeActionV2.Release)=>"manufacturing.engineering.approve",
  ("Manufacturing.Engineering","Method",EngineeringChangeActionV2.Obsolete)=>"manufacturing.engineering.write",
  _=>throw new ArgumentException("Unsupported typed owner action.")
 };
 public static string[] RequiredPermissions(IEnumerable<ChangeCommandV2> commands)=>commands.Select(RequiredPermission).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
 public static string Digest(Guid tenant,Guid company,Guid changeId,IEnumerable<ChangeCommandV2> commands)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{TenantId=tenant,CompanyId=company,ChangeId=changeId,Commands=commands.OrderBy(x=>x.LineId).ToArray()}))));
 public static string CommandDigest(Guid tenant,Guid company,Guid changeId,ChangeCommandV2 command)=>Digest(tenant,company,changeId,[command]);
 public static string AuthorityDigest(ChangeImplementationRequestedV2 m)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{m.TenantId,m.CompanyId,ChangeId=m.Id,m.OperationId,m.CorrelationId,m.ApprovedChangeVersion,m.RequestedBy,m.ApprovedBy,m.ApprovedAt,m.Deadline,CapturedPermissions=m.CapturedPermissions.Order(StringComparer.Ordinal).ToArray(),m.ApprovedPayloadDigest}))));
 public static void Validate(ChangeImplementationRequestedV2 m)
 {
  if(m.PublisherOwner!=Publisher||m.EventId==Guid.Empty||m.TenantId==Guid.Empty||m.CompanyId==Guid.Empty||m.Id==Guid.Empty||m.Version<=0||m.OperationId==Guid.Empty||m.CorrelationId is null||m.CorrelationId==Guid.Empty||m.RequestedBy==Guid.Empty||m.ApprovedBy==Guid.Empty||m.ApprovedAt==default||m.ApprovedAt>m.Timestamp||m.ApprovedChangeVersion<=0||m.Commands==null||m.CapturedPermissions==null||m.Commands.Count is <1 or >100||m.Commands.Any(x=>x.LineId==Guid.Empty||x.TargetId==Guid.Empty||x.ExpectedVersion<=0)||m.Commands.Select(x=>x.LineId).Distinct().Count()!=m.Commands.Count||m.Commands.GroupBy(x=>new{x.Owner,x.Kind,x.TargetId}).Any(x=>x.Count()>1))throw new ArgumentException("Invalid approved change execution envelope.");
  if(!string.Equals(m.ApprovedPayloadDigest,Digest(m.TenantId,m.CompanyId,m.Id,m.Commands),StringComparison.Ordinal))throw new ArgumentException("Approved command digest does not match canonical payload.");
  if(!m.CapturedPermissions.Order(StringComparer.Ordinal).SequenceEqual(RequiredPermissions(m.Commands),StringComparer.Ordinal))throw new ArgumentException("Captured authority must exactly match the closed owner action permission whitelist.");
  foreach(var c in m.Commands){if(c.Reason?.Length>500)throw new ArgumentException("Approved reasons are limited to 500 characters.");var required=RequiredPermission(c);if(!m.CapturedPermissions.Contains(required,StringComparer.Ordinal))throw new ArgumentException("Required owner action permission was not captured.");if(c.Action is EngineeringChangeActionV2.Obsolete or EngineeringChangeActionV2.Archive&&(string.IsNullOrWhiteSpace(c.Reason)||c.Reason.Length>1000))throw new ArgumentException("Destructive action requires an approved reason.");}
 }
}
