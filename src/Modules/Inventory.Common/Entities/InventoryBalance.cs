namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Tracks the quantity and value of an item at a specific warehouse/location/bin/lot/serial granularity.
/// This is the core inventory balance record.
/// </summary>
public class InventoryBalance : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? StorageLocationId { get; set; }
    public Guid? StorageBinId { get; set; }

    /// <summary>Inventory status (Available, Reserved, Quarantine, etc.).</summary>
    public InventoryStatus Status { get; set; } = InventoryStatus.Available;

    /// <summary>Lot number ID if lot-tracked.</summary>
    public Guid? LotId { get; set; }

    /// <summary>Serial number ID if serial-tracked.</summary>
    public Guid? SerialId { get; set; }

    /// <summary>Current quantity on hand in base UOM.</summary>
    public decimal QuantityOnHand { get; set; }

    /// <summary>Quantity that is reserved (allocated to orders).</summary>
    public decimal QuantityReserved { get; set; }

    /// <summary>Quantity that is on order (expected incoming).</summary>
    public decimal QuantityOnOrder { get; set; }

    /// <summary>Quantity that is available to promise (OnHand - Reserved).</summary>
    public decimal QuantityAvailable { get; set; }

    /// <summary>Unit cost (weighted average or standard cost).</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Total inventory value (QuantityOnHand * UnitCost).</summary>
    public decimal InventoryValue { get; set; }

    /// <summary>Last date/time this balance was updated.</summary>
    public DateTime LastUpdatedAt { get; set; }

    /// <summary>Last transaction that affected this balance.</summary>
    public Guid? LastTransactionId { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual StorageLocation? StorageLocation { get; set; }
    public virtual StorageBin? StorageBin { get; set; }
}

public enum InventoryStatus
{
    Available = 0,
    Reserved = 1,
    Quarantine = 2,
    InTransit = 3,
    Inspection = 4,
    Blocked = 5,
    Scrap = 6,
    Rework = 7,
    Consignment = 8
}
