using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing.Contracts;
/// <summary>Full version eligibility snapshot. Archive emits IsActive=false without changing ReleasedSnapshotJson; consumers retain historical executable evidence.</summary>
[EventName("Erp.Manufacturing.Routing.RoutingVersionChanged.V1")]
public sealed record RoutingVersionChangedV1 : IIntegrationEvent
{
 public required Guid EventId {get;init;}
 public DateTimeOffset Timestamp {get;init;}=DateTimeOffset.UtcNow;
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
 public required string Status {get;init;}
 public required bool IsActive {get;init;}
 public required bool IsReleased {get;init;}
 public string? SnapshotJson {get;init;}
 public IReadOnlyList<RoutingSourceEvidenceV1> SourceEvidence {get;init;}=[];
 public required DateOnly EffectiveFrom {get;init;}
 public DateOnly? EffectiveTo {get;init;}
 public required decimal MinimumLotSize {get;init;}
 public required decimal MaximumLotSize {get;init;}
}
