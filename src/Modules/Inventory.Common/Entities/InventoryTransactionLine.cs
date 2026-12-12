namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Individual line of an inventory transaction, recording the movement of a specific item.
/// </summary>
public class InventoryTransactionLine : BaseEntity
{
    public Guid InventoryTransactionId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? FromStorageLocationId { get; set; }
    public Guid? FromStorageBinId { get; set; }
    public Guid? ToStorageLocationId { get; set; }
    public Guid? ToStorageBinId { get; set; }

    /// <summary>Lot number ID if lot-tracked.</summary>
    public Guid? LotId { get; set; }

    /// <summary>Serial number ID if serial-tracked.</summary>
    public Guid? SerialId { get; set; }

    /// <summary>Quantity moved in transaction UOM.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Unit of measure for this line.</summary>
    public Guid UomId { get; set; }

    /// <summary>Quantity in base UOM.</summary>
    public decimal QuantityBase { get; set; }

    /// <summary>Unit cost at time of transaction.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Total line cost (QuantityBase * UnitCost).</summary>
    public decimal LineCost { get; set; }

    /// <summary>Inventory status after transaction.</summary>
    public InventoryStatus ResultingStatus { get; set; } = InventoryStatus.Available;

    /// <summary>GL account for inventory posting.</summary>
    public Guid? InventoryAccountId { get; set; }

    /// <summary>GL account for cost offset (COGS, variance, etc.).</summary>
    public Guid? OffsetAccountId { get; set; }

    public int LineNumber { get; set; }

    public virtual InventoryTransaction InventoryTransaction { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual StorageLocation? FromStorageLocation { get; set; }
    public virtual StorageBin? FromStorageBin { get; set; }
    public virtual StorageLocation? ToStorageLocation { get; set; }
    public virtual StorageBin? ToStorageBin { get; set; }
}
