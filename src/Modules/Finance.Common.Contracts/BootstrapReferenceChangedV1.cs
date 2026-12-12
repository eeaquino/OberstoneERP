using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Finance.Common.Contracts;
/// <summary>Full tenant bootstrap/currency snapshot, tenant-global CompanyId=Guid.Empty. Distinct from company/site scope events.</summary>
[EventName("Erp.Finance.Common.BootstrapReferenceChanged.V1")]
public sealed record BootstrapReferenceChangedV1:IIntegrationEvent
{
    public required Guid EventId {get;init;}
    public Guid? CorrelationId {get;init;}
    public Guid? CausationId {get;init;}
    public DateTimeOffset Timestamp {get;init;}=DateTimeOffset.UtcNow;
    public required Guid TenantId {get;init;}
    public Guid CompanyId {get;init;}=Guid.Empty;
    public required Guid Id {get;init;}
    public required long Version {get;init;}
    public required string Kind {get;init;}
    public required string Code {get;init;}
    public required string Name {get;init;}
    public required bool IsActive {get;init;}
    public bool IsDeleted {get;init;}
    public string? TimeZoneId {get;init;}
    public string? Locale {get;init;}
    public string? Symbol {get;init;}
    public int? DecimalPlaces {get;init;}
}
