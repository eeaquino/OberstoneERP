using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;
/// <summary>Explicit trusted command authority, not a fabricated HTTP request or request-scope adapter.</summary>
internal sealed record BomCommandAuthority(Guid TenantId,Guid CompanyId,Guid UserId,IReadOnlySet<string> Permissions)
{
 internal bool HasPermission(string permission)=>Permissions.Contains(permission);
 internal static BomCommandAuthority FromHttp(IRequestScope scope)=>new(scope.TenantId,scope.CompanyId,scope.UserId,new HashSet<string>(new[]{"Read","Create","Update","Delete","Clone","Validate","Release","Archive"}.Select(x=>"Manufacturing.BillOfMaterials."+x).Where(scope.HasPermission),StringComparer.Ordinal));
 internal void Require(string action)
 {
  if(TenantId==Guid.Empty||CompanyId==Guid.Empty||UserId==Guid.Empty||!HasPermission("Manufacturing.BillOfMaterials."+action))throw new ApiException(403,"PermissionDenied","Authenticated command scope and owner action permission required.");
 }
}
internal sealed record BomOwnerCommandResult(Guid OperationId,Guid TargetId,long ResultVersion,string Status,string IssuesJson,bool HasReleasedSnapshot);
