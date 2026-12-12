using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
[EventName("Erp.Finance.ItemAccounting.PartAccountingReadinessChanged")]
public sealed record PartAccountingReadinessChangedV1 : IIntegrationEvent
{
 public int SchemaVersion { get; init; } = 1;
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
 public required Guid EventId { get; init; }
 public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
 public required Guid TenantId { get; init; }
 public required Guid CompanyId { get; init; }
 public required Guid Id { get; init; }
 public required long Version { get; init; }
 public long PartSourceVersion { get; init; }
 public long PartTypeSourceVersion { get; init; }
 public string? ItemType { get; init; }
 public string? ProductType { get; init; }
 public long CompanySourceVersion { get; init; }
 public Guid? BaseCurrencyId { get; init; }
 public long BaseCurrencySourceVersion { get; init; }
 public string[] RequiredRoles { get; init; } = [];
 public bool IsReady { get; init; }
 public string[] IssueCodes { get; init; } = [];
 public DateOnly EffectiveDate { get; init; }
 public Guid? SiteId { get; init; }
 public Guid? WarehouseId { get; init; }
}
[EventName("Erp.Finance.ItemAccounting.PostingProfileChanged")]
public sealed record PostingProfileChangedV1(Guid EventId, DateTimeOffset Timestamp, Guid TenantId, Guid CompanyId, Guid Id, long Version, bool IsReleased, bool IsActive) : IIntegrationEvent
{
 public int SchemaVersion { get; init; } = 1;
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
[EventName("Erp.Finance.ItemAccounting.PostingGroupChanged")]
public sealed record PostingGroupChangedV1(Guid EventId, DateTimeOffset Timestamp, Guid TenantId, Guid CompanyId, Guid Id, long Version, string Code, string Name, bool IsActive) : IIntegrationEvent
{
 public int SchemaVersion { get; init; } = 1;
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
[EventName("Erp.Finance.ItemAccounting.AccountingAssignmentChanged")]
public sealed record AccountingAssignmentChangedV1(Guid EventId, DateTimeOffset Timestamp, Guid TenantId, Guid CompanyId, Guid Id, long Version, string TargetKind, Guid TargetId, bool IsActive) : IIntegrationEvent
{
 public int SchemaVersion { get; init; } = 1;
 public Guid? CorrelationId { get; init; }
 public Guid? CausationId { get; init; }
}
