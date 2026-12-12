namespace OberstoneERP.Modules.Inventory.Costing.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;


/// <summary>
/// Represents a cost layer for FIFO/LIFO/Specific Identification costing methods.
/// Each receipt creates a cost layer that is consumed as inventory is issued.
/// </summary>
public class InventoryCostLayer : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Reference to the inventory transaction that created this layer.</summary>
    public Guid ReceiptTransactionId { get; set; }

    /// <summary>Original quantity received in this layer.</summary>
    public decimal OriginalQuantity { get; set; }

    /// <summary>Remaining quantity available to consume.</summary>
    public decimal RemainingQuantity { get; set; }

    /// <summary>Unit cost of this layer.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Total cost of this layer (OriginalQuantity * UnitCost).</summary>
    public decimal TotalCost { get; set; }

    /// <summary>Remaining cost value (RemainingQuantity * UnitCost).</summary>
    public decimal RemainingCost { get; set; }

    /// <summary>Costing method for this layer.</summary>
    public CostingMethod CostingMethod { get; set; }

    /// <summary>Date this layer was created (receipt date).</summary>
    public DateTime LayerDate { get; set; }

    /// <summary>Lot number ID if lot-tracked.</summary>
    public Guid? LotId { get; set; }

    /// <summary>Serial number ID if serial-tracked.</summary>
    public Guid? SerialId { get; set; }

    /// <summary>Indicates if this layer is fully consumed.</summary>
    public bool IsClosed { get; set; }

    /// <summary>Date this layer was fully consumed.</summary>
    public DateTime? ClosedAt { get; set; }

    // Navigation


}
