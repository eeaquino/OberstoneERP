namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a storage location (aisle/rack/shelf) within a zone.
/// Locations contain individual bins.
/// </summary>
public class StorageLocation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? StorageZoneId { get; set; }

    /// <summary>Unique location code within the warehouse (e.g., "A-01", "RACK-B").</summary>
    public string Code { get; set; } = string.Empty;

    public string? Name { get; set; }

    /// <summary>Location type determines the physical layout.</summary>
    public StorageLocationType LocationType { get; set; } = StorageLocationType.Floor;

    /// <summary>Aisle identifier for grouping locations.</summary>
    public string? Aisle { get; set; }

    /// <summary>Rack number within the aisle.</summary>
    public string? Rack { get; set; }

    /// <summary>Shelf level within the rack.</summary>
    public int? ShelfLevel { get; set; }

    /// <summary>Maximum weight capacity in kg.</summary>
    public decimal? MaxWeightCapacity { get; set; }

    /// <summary>Maximum volume capacity in cubic meters.</summary>
    public decimal? MaxVolumeCapacity { get; set; }

    /// <summary>Maximum number of pallets allowed.</summary>
    public int? MaxPalletCount { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual StorageZone? StorageZone { get; set; }
    public virtual ICollection<StorageBin> StorageBins { get; set; } = [];
}

public enum StorageLocationType
{
    Floor = 0,
    Rack = 1,
    Shelf = 2,
    Drawer = 3,
    PalletPosition = 4,
    FlowRack = 5,
    DriveThrough = 6,
    Cantilever = 7,
    Mezzanine = 8
}
