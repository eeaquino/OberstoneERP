using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Inventory.Common.Contracts;

/// <summary>Full catalog snapshot. Uom/global Conversion are tenant-global (CompanyId = Guid.Empty); item Conversion uses its part company.
/// Conversion direction: target quantity = base quantity * ConversionFactor; no inferred multi-hop conversions.
/// Bin eligibility is active warehouse + active location + active bin, with BinType governing use.</summary>
[EventName("Erp.Inventory.Common.InventoryReferenceChanged.V1")]
public sealed record InventoryReferenceChangedV1 : IIntegrationEvent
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
    public Guid? SiteId { get; init; }
    public Guid? WarehouseId { get; init; }
    public Guid? StorageLocationId { get; init; }
    public Guid? BaseUomId { get; init; }
    public Guid? TargetUomId { get; init; }
    public Guid? ItemId { get; init; }
    public decimal? ConversionFactor { get; init; }
    public int? UomClass { get; init; }
    public int? DecimalPlaces { get; init; }
    public int? BinType { get; init; }
    public int? WarehouseType { get; init; }
    public decimal? MaxWeightCapacity { get; init; }
    public decimal? MaxVolumeCapacity { get; init; }
    public decimal? MaxItemQuantity { get; init; }
    public int? MaxSkuCount { get; init; }
}
