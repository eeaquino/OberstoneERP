using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
[EventName("Erp.Finance.ChartOfAccounts.AccountReferenceChanged")]
public sealed record AccountReferenceChangedV1 : IIntegrationEvent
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
 public required string Code { get; init; }
 public required string Name { get; init; }
 public bool IsActive { get; init; }
 public bool IsPostingAllowed { get; init; }
 public bool IsControlAccount { get; init; }
 public Guid AccountTypeId { get; init; }
 public Guid? AccountGroupId { get; init; }
 public Guid? CurrencyId { get; init; }
 public string[] AllowedRoles { get; init; } = [];
 public DateOnly? OpenedDate { get; init; }
 public DateOnly? ClosedDate { get; init; }
 public bool RequiresCostCenter { get; init; }
 public bool RequiresProfitCenter { get; init; }
}
