using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Inventory.Items.Contracts;

public abstract record ItemSnapshotV1 : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public required Guid TenantId { get; init; }
    public required Guid CompanyId { get; init; }
    public required Guid Id { get; init; }
    public required long Version { get; init; }
    public Guid? CorrelationId { get; init; }
    public Guid? CausationId { get; init; }
    public bool IsActive { get; init; }
}
[EventName("Erp.Inventory.Items.PartChanged.v1")]
public sealed record PartChangedV1 : ItemSnapshotV1
{
    public required string PartNumber { get; init; }
    public required string Name { get; init; }
    public Guid ItemGroupId { get; init; }
    public Guid? ProductFamilyId { get; init; }
    public required string ItemType { get; init; }
    public required string ProductType { get; init; }
    public required string SetupStatus { get; init; }
    public required string LifecycleStatus { get; init; }
    public DateOnly? LifecycleEffectiveDate { get; init; }
    public string? LifecycleChangeReason { get; init; }
    public Guid BaseUomId { get; init; }
    public Guid? PurchaseUomId { get; init; }
    public Guid? SalesUomId { get; init; }
    public Guid? ProductionUomId { get; init; }
    public required string RevisionControl { get; init; }
    public required string SerialTracking { get; init; }
    public required string LotTracking { get; init; }
    public PartCapabilitiesV1? Capabilities { get; init; }
}
[EventName("Erp.Inventory.Items.ItemGroupChanged.v1")]
public sealed record ItemGroupChangedV1 : ItemSnapshotV1
{
    public required string Code { get; init; }
    public required string Name { get; init; }
    public Guid? ParentItemGroupId { get; init; }
}
[EventName("Erp.Inventory.Items.ProductFamilyChanged.v1")]
public sealed record ProductFamilyChangedV1 : ItemSnapshotV1
{
    public required string Code { get; init; }
    public required string Name { get; init; }
}
[EventName("Erp.Inventory.Items.RevisionReferenceChanged.v1")]
public sealed record RevisionReferenceChangedV1 : ItemSnapshotV1
{
    public Guid PartId { get; init; }
    public long PartVersion { get; init; }
    public required string RevisionCode { get; init; }
    public required string Status { get; init; }
    public string? Specification { get; init; }
    public DateOnly? EffectiveFrom { get; init; }
    public DateOnly? EffectiveTo { get; init; }
    public bool IsDefault { get; init; }
    public Guid? ApprovedBy { get; init; }
    public DateTimeOffset? ApprovedAt { get; init; }
    public Guid? ClonedFromRevisionId { get; init; }
}
