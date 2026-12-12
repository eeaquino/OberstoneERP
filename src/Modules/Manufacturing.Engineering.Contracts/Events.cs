using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
public abstract record EngineeringEventV1 : IIntegrationEvent
{
 public Guid EventId {get;init;}=Guid.CreateVersion7(); public DateTimeOffset Timestamp {get;init;}=DateTimeOffset.UtcNow;
 public required Guid TenantId {get;init;} public required Guid CompanyId {get;init;} public required Guid Id {get;init;} public required long Version {get;init;}
 public Guid? CorrelationId {get;init;} public Guid? CausationId {get;init;}
}
public sealed record ComponentOperationAllocationV1(Guid ComponentId,Guid OperationId,decimal Fraction);
public sealed record EvidenceV1(string Kind,Guid Id,long ExpectedVersion,long ObservedVersion,DateTimeOffset? ObservedAt)
{
 public string Status=>ObservedVersion==0?"Unavailable":ObservedVersion<ExpectedVersion?"AwaitingVersion":"Observed";
 public string Freshness=>"ObservedNotAuthoritative";
}
[EventName("Erp.Manufacturing.Engineering.MethodReadinessChanged.v1")]
public sealed record MethodReadinessChangedV1 : EngineeringEventV1
{
 public Guid PartId {get;init;} public Guid? RevisionId {get;init;} public Guid? SiteId {get;init;} public long PartSourceVersion {get;init;} public long RevisionSourceVersion {get;init;}
 public bool IsReady {get;init;} public string[] IssueCodes {get;init;}=[]; public EvidenceV1[] Evidence {get;init;}=[];
}
[EventName("Erp.Manufacturing.Engineering.ManufacturingMethodReleased.v1")]
public sealed record ManufacturingMethodReleasedV1 : EngineeringEventV1
{
 public Guid MethodId {get;init;} public Guid PartId {get;init;} public Guid? RevisionId {get;init;} public Guid? SiteId {get;init;} public string Code {get;init;}="";
 public Guid BomVersionId {get;init;} public long BomSourceVersion {get;init;} public Guid? RoutingVersionId {get;init;} public long RoutingSourceVersion {get;init;}
 public long PartSourceVersion {get;init;} public long RevisionSourceVersion {get;init;} public DateOnly EffectiveFrom {get;init;} public DateOnly? EffectiveTo {get;init;}
 public decimal MinimumQuantity {get;init;} public decimal? MaximumQuantity {get;init;} public bool IsDefault {get;init;} public string ProductionPolicy {get;init;}="Manufactured";
 // Output is canonical part-base UOM. A nonzero factor is published only after local compatibility validation.
 public Guid OutputUomId {get;init;} public decimal OutputBaseQuantity {get;init;} public decimal OutputToPartBaseFactor {get;init;}
 public string BomSnapshotJson {get;init;}=""; public string? RoutingSnapshotJson {get;init;} public string RevisionSnapshotJson {get;init;}="";
 public ComponentOperationAllocationV1[] Allocations {get;init;}=[]; public EvidenceV1[] Evidence {get;init;}=[];
}
[EventName("Erp.Manufacturing.Engineering.ManufacturingMethodObsoleted.v1")]
public sealed record ManufacturingMethodObsoletedV1 : EngineeringEventV1 {public Guid PartId {get;init;} public Guid? RevisionId {get;init;} public string Reason {get;init;}="";}
public sealed record ChangeTargetV1(string Owner,string Kind,Guid TargetId,long ExpectedVersion);
[EventName("Erp.Manufacturing.Engineering.ChangeImplementationRequested.v1")]
public sealed record ChangeImplementationRequestedV1 : EngineeringEventV1 { public ChangeTargetV1[] Targets {get;init;}=[]; }
// Owners publish confirmation only after their actual target change commits. Approval alone never confirms implementation.
[EventName("Erp.Manufacturing.Engineering.ChangeImplementationConfirmed.v1")]
public sealed record ChangeImplementationConfirmedV1 : EngineeringEventV1 {public required string Owner {get;init;} public required string Kind {get;init;} public Guid TargetId {get;init;} public long ExpectedVersion {get;init;} public long ImplementedVersion {get;init;} public bool Succeeded {get;init;} public string? Error {get;init;}}
