using System.Text.Json;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing;
/// <summary>Owner command authority, not an HTTP request scope. Background authority can only be reconstructed from the verified durable approved envelope.</summary>
internal sealed class RoutingCommandAuthority
{
 public Guid TenantId {get;}public Guid CompanyId {get;}public Guid ActorId {get;}
 private readonly IReadOnlyList<string> permissions;
 private RoutingCommandAuthority(Guid tenant,Guid company,Guid actor,IReadOnlyList<string> permissions){TenantId=tenant;CompanyId=company;ActorId=actor;this.permissions=permissions;}
 internal static RoutingCommandAuthority FromHttp(IRequestScope scope,string permission){Api.RequirePermission(scope,permission);return new(scope.TenantId,scope.CompanyId,scope.UserId,[permission]);}
 internal static RoutingCommandAuthority FromReceipt(RoutingChangeReceipt receipt)
 {
  var approved=JsonSerializer.Deserialize<ChangeImplementationRequestedV2>(receipt.ApprovedRequestJson)??throw new InvalidOperationException("Missing persisted approval authority.");
  ChangeExecutionProtocolV2.Validate(approved);
  if(receipt.AuthorityDigest!=Digest(approved)||receipt.TenantId!=approved.TenantId||receipt.CompanyId!=approved.CompanyId||receipt.ChangeId!=approved.Id||receipt.ApprovedChangeVersion!=approved.ApprovedChangeVersion||receipt.ApprovedPayloadDigest!=approved.ApprovedPayloadDigest||!approved.Commands.Any(c=>c.LineId==receipt.LineId&&ChangeExecutionProtocolV2.CommandDigest(approved.TenantId,approved.CompanyId,approved.Id,c)==receipt.CommandDigest))throw new InvalidOperationException("Persisted approval authority integrity mismatch.");
  return new(approved.TenantId,approved.CompanyId,approved.ApprovedBy,approved.CapturedPermissions);
 }
 internal static string Digest(ChangeImplementationRequestedV2 m)=>ChangeExecutionProtocolV2.AuthorityDigest(m);
 internal void Require(string permission){if(TenantId==Guid.Empty||CompanyId==Guid.Empty||ActorId==Guid.Empty||!permissions.Contains(permission,StringComparer.Ordinal))throw new ApiException(403,"permission_denied","Verified owner command authority does not permit this action.");}
 internal void Changed(SetupEntity entity)
 {
  if(entity.TenantId!=TenantId||entity.CompanyId!=CompanyId)throw new ApiException(404,"not_found","Target does not belong to approved owner command scope.");
  if(entity.Version<=0||entity.Version==long.MaxValue)throw new ApiException(409,"invalid_version","Target version cannot advance.");
  entity.Version++;entity.ModifiedAt=DateTimeOffset.UtcNow;entity.ModifiedBy=ActorId;
 }
}
