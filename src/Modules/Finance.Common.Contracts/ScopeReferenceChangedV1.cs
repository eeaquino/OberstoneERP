using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Finance.Common.Contracts;

/// <summary>Full authoritative Company or Site snapshot. Inactive/deleted snapshots are retained by consumers.</summary>
[EventName("Erp.Finance.Common.ScopeReferenceChanged.V1")]
public sealed record ScopeReferenceChangedV1 : IIntegrationEvent
{
    public required Guid EventId { get; init; }
    public Guid? CorrelationId { get; init; }
    public Guid? CausationId { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public required Guid TenantId { get; init; }
    public required Guid CompanyId { get; init; }
    public required Guid Id { get; init; }
    public required long Version { get; init; }
    public required string Kind { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required bool IsActive { get; init; }
    public bool IsDeleted { get; init; }
    public string? TimeZoneId { get; init; }
    /// <summary>Company.DefaultCurrencyId for Company snapshots only; null for Site and legacy snapshots.
    /// Null is unknown currency evidence, never an inferred/default currency.</summary>
    public Guid? CurrencyId { get; init; }
}
