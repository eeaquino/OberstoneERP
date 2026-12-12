using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Purchasing.Common.Contracts;
public enum SupplierServiceType { SubcontractOperation=0, PurchasedService=1 }
/// <summary>Independent purchasing supplier; not the Finance AP canonical vendor.</summary>
[EventName("Erp.Purchasing.Common.SupplierReferenceChanged.V1")]
public sealed record SupplierReferenceChangedV1 : IIntegrationEvent
{
 public required Guid EventId {get;init;}
 public Guid? CorrelationId {get;init;}
 public Guid? CausationId {get;init;}
 public DateTimeOffset Timestamp {get;init;}=DateTimeOffset.UtcNow;
 public required Guid TenantId {get;init;}
 public required Guid CompanyId {get;init;}
 public required Guid Id {get;init;}
 public required long Version {get;init;}
 public required string Code {get;init;}
 public required string Name {get;init;}
 public required bool IsActive {get;init;}
 public required bool IsDeleted {get;init;}
 public required string Status {get;init;}
}
/// <summary>Full nominal UnitService quote. Capture exact Version and economics; no currency conversion or inferred prices.</summary>
[EventName("Erp.Purchasing.Common.SupplierServiceReferenceChanged.V1")]
public sealed record SupplierServiceReferenceChangedV1 : IIntegrationEvent
{
 public required Guid EventId {get;init;}
 public Guid? CorrelationId {get;init;}
 public Guid? CausationId {get;init;}
 public DateTimeOffset Timestamp {get;init;}=DateTimeOffset.UtcNow;
 public required Guid TenantId {get;init;}
 public required Guid CompanyId {get;init;}
 public required Guid Id {get;init;}
 public required long Version {get;init;}
 public required string Code {get;init;}
 public required string Name {get;init;}
 public required bool IsActive {get;init;}
 public required bool IsDeleted {get;init;}
 public required string Status {get;init;}
 public required Guid SupplierId {get;init;}
 public required SupplierServiceType ServiceType {get;init;}
 public required Guid CurrencyId {get;init;}
 public required Guid ServiceUomId {get;init;}
 public required decimal UnitPrice {get;init;}
 public required DateOnly EffectiveFrom {get;init;}
 public DateOnly? EffectiveTo {get;init;}
 public string PricingBasis {get;init;}="UnitService";
}
