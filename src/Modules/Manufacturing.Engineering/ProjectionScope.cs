using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
internal static class EngineeringProjectionScope
{
 internal static Guid Generation(IProjectionExecutionContext? context,Guid tenant,Guid company,bool writing=false)
 {
  var scope=context?.Current;if(scope is null)return ProjectionGenerations.Legacy;
  if(scope.Owner!="Manufacturing.Engineering"||scope.TenantId!=tenant||(!scope.AllCompanies&&company!=Guid.Empty&&scope.CompanyId!=company)||scope.GenerationId==Guid.Empty)throw new InvalidOperationException("Projection execution scope mismatch.");
  if(writing&&scope.ReadOnly)throw new InvalidOperationException("Read-only projection execution cannot invoke a handler.");
  return scope.GenerationId;
 }
}
