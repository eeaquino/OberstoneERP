using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing.Contracts;
[EventName("Erp.Manufacturing.Routing.RoutingVersionReleased.V1")]
public sealed record RoutingVersionReleasedV1 : IIntegrationEvent
{
 public required Guid EventId {get;init;}
 public DateTimeOffset Timestamp {get;init;} = DateTimeOffset.UtcNow;
 public required Guid TenantId {get;init;}
 public required Guid CompanyId {get;init;}
 public required Guid Id {get;init;}
 public required long Version {get;init;}
 public required Guid RoutingFamilyId {get;init;}
 public required string Code {get;init;}
 public required string RoutingVersion {get;init;}
 public required Guid PartId {get;init;}
 public required Guid RevisionId {get;init;}
 public required Guid SiteId {get;init;}
 public required DateOnly EffectiveFrom {get;init;}
 public DateOnly? EffectiveTo {get;init;}
 public required decimal MinimumLotSize {get;init;}
 public required decimal MaximumLotSize {get;init;}
 public required string SnapshotJson {get;init;}
 public required IReadOnlyList<RoutingSourceEvidenceV1> SourceEvidence {get;init;}
}
public sealed record RoutingSourceEvidenceV1(string Owner,string Kind,Guid Id,long Version,Guid EventId,DateTimeOffset ObservedAt);
