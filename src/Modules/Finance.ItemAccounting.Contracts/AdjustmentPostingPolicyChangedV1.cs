using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
[EventName("Erp.Finance.ItemAccounting.AdjustmentPostingPolicyChanged.v1")]
public sealed record AdjustmentPostingPolicyChangedV1 : IIntegrationEvent
{
 public int SchemaVersion { get; init; } = 1;
 public Guid EventId { get; init; } = Guid.CreateVersion7();
 public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
 public required Guid TenantId { get; init; }
 public required Guid CompanyId { get; init; }
 public required Guid Id { get; init; }
 public required long Version { get; init; }
 public required Guid AdjustmentTypeId { get; init; }
 public required long RequiredTypeVersion { get; init; }
 public Guid? CurrencyId { get; init; }
 public long RequiredCurrencyVersion { get; init; }
 public Guid FamilyId { get; init; }
 public int Revision { get; init; }
 public Guid? SiteId { get; init; }
 public DateOnly EffectiveFrom { get; init; }
 public DateOnly? EffectiveTo { get; init; }
 public bool IsActive { get; init; }
 public bool IsReleased { get; init; }
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
