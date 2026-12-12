using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing.Contracts;
/// <summary>Complete owner catalog snapshot; no GL authority or posting data. Archived identities retain source versions.</summary>
[EventName("Erp.Inventory.Costing.CostAdjustmentTypeChanged.v1")]
public sealed record CostAdjustmentTypeChangedV1 : IIntegrationEvent
{
 public Guid EventId { get; init; } = Guid.CreateVersion7();
 public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
 public required Guid TenantId { get; init; }
 public required Guid CompanyId { get; init; }
 public required Guid Id { get; init; }
 public required long Version { get; init; }
 public required string Code { get; init; }
 public required string Name { get; init; }
 public required string Direction { get; init; }
 public bool RequiresApproval { get; init; }
 public bool RequiresReason { get; init; } = true;
 public bool AllowPhysicalInventory { get; init; }
 public bool AllowCycleCount { get; init; }
 public bool AllowManualAdjustment { get; init; }
 public int SortOrder { get; init; }
 public bool IsActive { get; init; }
 public bool IsDeleted { get; init; }
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
