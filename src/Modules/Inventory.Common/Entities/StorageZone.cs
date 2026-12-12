namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a storage zone within a warehouse (e.g., Bulk, Pick, Receiving, Shipping).
/// Zones group storage locations for organizational and strategy purposes.
/// </summary>
public class StorageZone : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Unique zone code within the warehouse.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Type of zone determines allowed operations.</summary>
    public StorageZoneType ZoneType { get; set; } = StorageZoneType.Bulk;

    /// <summary>Maximum weight capacity in kg.</summary>
    public decimal? MaxWeightCapacity { get; set; }

    /// <summary>Maximum volume capacity in cubic meters.</summary>
    public decimal? MaxVolumeCapacity { get; set; }

    /// <summary>Maximum number of pallets allowed.</summary>
    public int? MaxPalletCount { get; set; }

    /// <summary>Temperature range requirement for this zone (e.g., "2-8°C").</summary>
    public string? TemperatureZone { get; set; }

    /// <summary>Hazard class restriction for this zone.</summary>
    public string? HazardClass { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual ICollection<StorageLocation> StorageLocations { get; set; } = [];
}

public enum StorageZoneType
{
    Bulk = 0,
    Pick = 1,
    Receiving = 2,
    Shipping = 3,
    Quarantine = 4,
    Return = 5,
    Assembly = 6,
    Cooler = 7,
    Freezer = 8,
    Hazardous = 9,
    HighValue = 10,
    CrossDock = 11
}
