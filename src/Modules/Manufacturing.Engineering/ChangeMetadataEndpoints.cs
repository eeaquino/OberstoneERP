using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed class EngineeringChangePermissionsRequest {public ChangeCommandV2[] Commands {get;set;}=[];}
public sealed class EngineeringChangePermissionsEndpoint(IRequestScope scope):Endpoint<EngineeringChangePermissionsRequest,object>
{
 public override void Configure()=>Post("/api/v1/engineering-change-orders/required-permissions");
 public override async Task HandleAsync(EngineeringChangePermissionsRequest r,CancellationToken ct){Api.RequirePermission(scope,"manufacturing.engineering.read");EngineeringSetupService.CheckCommands(r.Commands);var required=ChangeExecutionProtocolV2.RequiredPermissions(r.Commands);await Send.OkAsync(new{RequiredPermissions=required,MissingPermissions=required.Where(x=>!scope.HasPermission(x)).ToArray(),AuthoritySource="Authenticated request scope; never caller-supplied audit/permission fields"},ct);}
}
public sealed class EngineeringChangeMetadataEndpoint(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure()=>Get("/api/v1/engineering-change-orders/metadata");
 public override async Task HandleAsync(CancellationToken ct)
 {
  Api.RequirePermission(scope,"manufacturing.engineering.read");var choices=new[]{("Inventory.Items","PartRevision",EngineeringChangeActionV2.Release), ("Inventory.Items","PartRevision",EngineeringChangeActionV2.Obsolete), ("Manufacturing.BillOfMaterials","Bom",EngineeringChangeActionV2.Release), ("Manufacturing.BillOfMaterials","Bom",EngineeringChangeActionV2.Archive), ("Manufacturing.Routing","Routing",EngineeringChangeActionV2.Release), ("Manufacturing.Routing","Routing",EngineeringChangeActionV2.Archive), ("Manufacturing.Engineering","Method",EngineeringChangeActionV2.Release), ("Manufacturing.Engineering","Method",EngineeringChangeActionV2.Obsolete)};
  await Send.OkAsync(new{ProtocolVersion=2,AuthoringFields=new[]{"Code","Title","Commands[].LineId","Commands[].Owner","Commands[].Kind","Commands[].TargetId","Commands[].ExpectedVersion","Commands[].Action","Commands[].Reason"},ServerCapturedFields=new[]{"TenantId","CompanyId","RequestedBy","ApprovedBy","ApprovedAt","ApprovedVersion","ApprovedPayloadDigest","CapturedPermissions","CorrelationId","OperationId"},RequiredLineFields=new[]{"LineId","Owner","Kind","TargetId","ExpectedVersion","Action"},StableLineIdentity="LineId and approved canonical payload digest survive retries; target mutation cannot be executed twice",PayloadMutationPolicy="Draft only; Approved commands/actions/reasons are immutable",SupportedActions=choices.Select(x=>new{Owner=x.Item1,Kind=x.Item2,Action=x.Item3.ToString(),ActionCode=(int)x.Item3,RequiredPermission=ChangeExecutionProtocolV2.RequiredPermission(new(Guid.Empty,x.Item1,x.Item2,Guid.Empty,1,x.Item3)),RequiredTargetState=x.Item3==EngineeringChangeActionV2.Release?(x.Item2 is "Method" or "PartRevision"?"Approved":"Draft"):x.Item3==EngineeringChangeActionV2.Obsolete?"Released":"Draft or Active",ReasonRequired=x.Item3!=EngineeringChangeActionV2.Release}),ReasonMaxLength=500,MaximumLines=100,ImplementationStatus=new[]{"WaitingForReferences","Succeeded","Rejected","Failed","TimedOut"},ImplementationCompletion="All exact owner lines must confirm actual domain mutation; no approval/receipt/audit-only success",RetryAuthorityPolicy="Original requester/approver, permissions, operation/correlation and UTC deadline are immutable; actual expiry requires a fresh approved ECO/correlation",AcknowledgementProof="Canonical AuthorityDigest and actual target result evidence",CloneSupported=false,GenericPatchSupported=false},ct);
 }
}
