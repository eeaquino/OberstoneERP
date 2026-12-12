using System.Text.Json;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed class EngineeringModule;
public sealed class ManufacturingMethod : SetupEntity {public string Code {get;set;}="";public string Name {get;set;}="";public Guid PartId {get;set;}}
public sealed class ManufacturingMethodVersion : SetupEntity
{
 public Guid MethodId {get;set;} public Guid PartId {get;set;} public Guid? RevisionId {get;set;} public Guid? SiteId {get;set;} public bool IsDefault {get;set;} public DateOnly EffectiveFrom {get;set;} public DateOnly? EffectiveTo {get;set;} public decimal MinimumQuantity {get;set;} public decimal? MaximumQuantity {get;set;}
 public void SetDefinition(MethodDefinition d){PartId=d.PartId;RevisionId=d.RevisionId;SiteId=d.SiteId;IsDefault=d.IsDefault;EffectiveFrom=d.EffectiveFrom;EffectiveTo=d.EffectiveTo;MinimumQuantity=d.MinimumQuantity;MaximumQuantity=d.MaximumQuantity;DefinitionJson=JsonSerializer.Serialize(d);}
 public string VersionCode {get;set;}="";public string Status {get;set;}="Draft";
 public string DefinitionJson {get;set;}="{}";public string? ReleaseSnapshotJson {get;set;} public string? ObsoleteEventJson {get;set;} public Guid? ClonedFromId {get;set;} public Guid? ReleaseOperationId {get;set;}
 public MethodDefinition Definition()=>JsonSerializer.Deserialize<MethodDefinition>(DefinitionJson)!;
}
public sealed record MethodDefinition(Guid PartId,Guid? RevisionId,Guid? SiteId,Guid BomVersionId,Guid? RoutingVersionId,long ExpectedPartVersion,long ExpectedRevisionVersion,long ExpectedBomVersion,long ExpectedRoutingVersion,DateOnly EffectiveFrom,DateOnly? EffectiveTo,decimal MinimumQuantity,decimal? MaximumQuantity,bool IsDefault,string ProductionPolicy,ComponentOperationAllocationV1[] Allocations,Guid? EcoId=null);
public sealed class EngineeringReference : ProjectionEntity
{
 public string Kind {get;set;}="";public long SourceVersion {get;set;}
 // Executable release evidence and current owner eligibility are independently monotonic facts.
 public long ReleaseSnapshotSourceVersion {get;set;} public long EligibilitySourceVersion {get;set;}
 public DateTimeOffset ObservedAt {get;set;} public string SnapshotJson {get;set;}="{}";public string EligibilitySnapshotJson {get;set;}="{}";
}
public sealed class EngineeringOperation : SetupEntity
{
 public Guid TargetId {get;set;} public Guid CorrelationId {get;set;} public long ExpectedVersion {get;set;} public string Kind {get;set;}="Release";public string Status {get;set;}="Pending";
 public string EvidenceJson {get;set;}="[]";public string IssuesJson {get;set;}="[]";public DateTimeOffset Deadline {get;set;} public int Attempts {get;set;}=1;
}
public sealed class EngineeringSelectionGuard : SetupEntity {public Guid PartId {get;set;}}
public sealed class EngineeringProjectionReceipt : ProjectionReceiptEntity {public Guid EventId {get;set;}public string Handler {get;set;}="";}
public sealed class EngineeringReceipt : SetupEntity {public Guid EventId {get;set;}public string Handler {get;set;}="";}
public sealed class EngineeringChange : SetupEntity {public string Code {get;set;}="";public string Title {get;set;}="";public string Status {get;set;}="Draft";public string TargetsJson {get;set;}="[]";public string ConfirmationsJson {get;set;}="[]";public Guid? OperationId {get;set;}public Guid? ApprovedBy {get;set;}public DateTimeOffset? ApprovedAt {get;set;}public long ApprovedVersion {get;set;}public string ApprovedPayloadDigest {get;set;}="";public string CapturedPermissionsJson {get;set;}="[]";}
public sealed class EngineeringChangeAuthority : SetupEntity {public Guid ChangeId {get;set;}public Guid CorrelationId {get;set;}public long RequestVersion {get;set;}public string RequestJson {get;set;}="{}";}
public sealed class EngineeringChangeExecution : SetupEntity
{
 public Guid ChangeId {get;set;}public Guid CorrelationId {get;set;}public Guid LineId {get;set;}public Guid TargetId {get;set;}public string CommandDigest {get;set;}="";public string Status {get;set;}="WaitingForReferences";public Guid? TargetOperationId {get;set;}public string RequestJson {get;set;}="{}";public string? ConfirmationJson {get;set;}
}
public sealed class EngineeringNotice : SetupEntity {public string Code {get;set;}="";public Guid ChangeId {get;set;}public string Summary {get;set;}="";public bool IsPublished {get;set;}}
public sealed record MethodVersionDto(Guid Id,long Version,Guid MethodId,string VersionCode,string Status,MethodDefinition Definition,Guid? ClonedFromId,Guid? OperationId,string? ReleaseSnapshotJson,ValidationResult Readiness,EvidenceV1[] Evidence,string[] AllowedActions);
public sealed record OperationDto(Guid Id,Guid CorrelationId,string Kind,string Status,Guid TargetId,long ExpectedVersion,DateTimeOffset Deadline,int Attempts,EvidenceV1[] Evidence,ValidationIssue[] Issues,bool CanRetry);
