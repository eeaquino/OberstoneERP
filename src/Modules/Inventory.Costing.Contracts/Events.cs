using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing.Contracts;
public abstract record CostingSnapshotV1 : IIntegrationEvent
{
 public Guid EventId { get; init; } = Guid.CreateVersion7();
 public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
 public required Guid TenantId { get; init; }
 public required Guid CompanyId { get; init; }
 public required Guid Id { get; init; }
 public required long Version { get; init; }
 public required Guid PartId { get; init; }
 public required long PartSourceVersion { get; init; }
 public required Guid PolicyId { get; init; }
 public required long PolicyVersion { get; init; }
 public required string CostingMethod { get; init; }
 public required Guid CurrencyId { get; init; }
 public Guid? SiteId { get; init; }
 public Guid? WarehouseId { get; init; }
 public DateOnly EffectiveFrom { get; init; }
 public DateOnly? EffectiveTo { get; init; }
 public bool IsActive { get; init; }
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
[EventName("Erp.Inventory.Costing.CostingPolicyChanged.v1")]
public sealed record CostingPolicyChangedV1 : CostingSnapshotV1 { public string Status { get; init; } = "Draft"; }
[EventName("Erp.Inventory.Costing.CostReadinessChanged.v1")]
public sealed record CostReadinessChangedV1 : CostingSnapshotV1
{
 public bool IsReady { get; init; }
 public Guid? StandardCostVersionId { get; init; }
 public long? StandardCostSourceVersion { get; init; }
 public string[] Issues { get; init; } = [];
}
