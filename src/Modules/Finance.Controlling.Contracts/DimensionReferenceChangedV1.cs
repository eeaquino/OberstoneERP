using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Finance.Controlling.Contracts;

/// <summary>Full immutable financial dimension snapshot; effectivity is [from,to).</summary>
[EventName("Erp.Finance.Controlling.DimensionReferenceChanged.v1")]
[EventVersion(1)]
public sealed record DimensionReferenceChangedV1 : IIntegrationEvent
{
 public Guid EventId { get; init; } = Guid.CreateVersion7();
 public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
 public required Guid TenantId { get; init; }
 public required Guid CompanyId { get; init; }
 public required Guid Id { get; init; }
 public required long Version { get; init; }
 public required string Kind { get; init; }
 public required string Code { get; init; }
 public required string Name { get; init; }
 public required bool IsActive { get; init; }
 public required bool IsDeleted { get; init; }
 public DateOnly? EffectiveFrom { get; init; }
 public DateOnly? EffectiveTo { get; init; }
 public Guid? ParentId { get; init; }
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
