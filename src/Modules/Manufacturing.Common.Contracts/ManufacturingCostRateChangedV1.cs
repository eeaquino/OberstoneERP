using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Common.Contracts;

/// <summary>Complete explicit nominal manufacturing rate snapshot; not a legacy resource cost or posted financial value.</summary>
[EventName("Erp.Manufacturing.Common.ManufacturingCostRateChanged.V1")]
public sealed record ManufacturingCostRateChangedV1 : IIntegrationEvent
{
    public required Guid EventId { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public required Guid TenantId { get; init; }
    public required Guid CompanyId { get; init; }
    public required Guid Id { get; init; }
    public required long Version { get; init; }
    public required string TargetKind { get; init; }
    public required Guid TargetId { get; init; }
    public required string RateKind { get; init; }
    public required Guid CurrencyId { get; init; }
    public required decimal AmountPerHour { get; init; }
    public required DateOnly EffectiveFrom { get; init; }
    public DateOnly? EffectiveTo { get; init; }
    public required string Status { get; init; }
    public required bool IsActive { get; init; }
    public Guid? CorrelationId { get; init; }
    public Guid? CausationId { get; init; }
}
