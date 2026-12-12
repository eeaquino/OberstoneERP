namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Contracts;

/// <summary>
/// Warehouse-level configuration for an item.
/// Controls warehouse-specific stocking parameters, bin assignments, and replenishment settings.
/// </summary>
public class ItemWarehouse : BaseEntity
{
    public Guid ItemId { get; set; }
    public Guid ItemSiteId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Indicates if this item is stocked in this warehouse.</summary>
    public bool IsStocked { get; set; } = true;

    /// <summary>Safety stock quantity for this warehouse.</summary>
    public decimal? SafetyStockQty { get; set; }

    /// <summary>Reorder point quantity for this warehouse.</summary>
    public decimal? ReorderPointQty { get; set; }

    /// <summary>Maximum stock level.</summary>
    public decimal? MaxStockQty { get; set; }

    /// <summary>Minimum stock level.</summary>
    public decimal? MinStockQty { get; set; }

    /// <summary>Default put-away bin.</summary>
    public Guid? DefaultPutawayBinId { get; set; }

    /// <summary>Default pick bin.</summary>
    public Guid? DefaultPickBinId { get; set; }

    /// <summary>Default receiving bin.</summary>
    public Guid? DefaultReceivingBinId { get; set; }

    /// <summary>Default shipping bin.</summary>
    public Guid? DefaultShippingBinId { get; set; }

    /// <summary>Fixed bin location (if dedicated storage).</summary>
    public Guid? FixedBinId { get; set; }

    /// <summary>Put-away strategy override for this item in this warehouse.</summary>
    public PutawayStrategy? PutawayStrategy { get; set; }

    /// <summary>Pick strategy override for this item in this warehouse.</summary>
    public PickStrategy? PickStrategy { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Item Item { get; set; } = null!;
    public virtual ItemSite ItemSite { get; set; } = null!;
}
