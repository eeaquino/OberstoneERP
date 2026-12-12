namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Site-level configuration for an item.
/// Controls site-specific settings like stocking policies, lead times, and ABC classification.
/// </summary>
public class ItemSite : BaseEntity
{
    public Guid ItemId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }

    /// <summary>ABC classification for cycle counting at this site.</summary>
    public ItemAbcClass AbcClass { get; set; } = ItemAbcClass.C;

    /// <summary>Cycle count interval in days (override of ABC default).</summary>
    public int? CycleCountIntervalDays { get; set; }

    /// <summary>Indicates if this item is stocked at this site.</summary>
    public bool IsStocked { get; set; } = true;

    /// <summary>Indicates if this item is purchasable for this site.</summary>
    public bool IsPurchasable { get; set; } = true;

    /// <summary>Indicates if this item is manufactured at this site.</summary>
    public bool IsManufacturable { get; set; }

    /// <summary>Indicates if this item is sellable from this site.</summary>
    public bool IsSellable { get; set; } = true;

    /// <summary>Site-specific lead time override in days.</summary>
    public int? LeadTimeDays { get; set; }

    /// <summary>Safety stock quantity for this site.</summary>
    public decimal? SafetyStockQty { get; set; }

    /// <summary>Reorder point quantity for this site.</summary>
    public decimal? ReorderPointQty { get; set; }

    /// <summary>Maximum stock level for this site.</summary>
    public decimal? MaxStockQty { get; set; }

    /// <summary>Minimum stock level for this site.</summary>
    public decimal? MinStockQty { get; set; }

    /// <summary>Default put-away bin for this item at this site.</summary>
    public Guid? DefaultPutawayBinId { get; set; }

    /// <summary>Default pick bin for this item at this site.</summary>
    public Guid? DefaultPickBinId { get; set; }

    /// <summary>Default receiving warehouse at this site.</summary>
    public Guid? DefaultWarehouseId { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Item Item { get; set; } = null!;
    public virtual ICollection<ItemWarehouse> ItemWarehouses { get; set; } = [];
}

public enum ItemAbcClass
{
    A = 0, // High value/frequency - counted most often
    B = 1, // Medium
    C = 2  // Low - counted least often
}
