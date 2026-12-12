namespace OberstoneERP.Modules.Inventory.Replenishment.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Defines a replenishment rule that determines how an item is replenished.
/// Supports Kanban, Min/Max, Reorder Point, and manual replenishment strategies.
/// </summary>
public class ReplenishmentRule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Replenishment strategy.</summary>
    public ReplenishmentStrategy Strategy { get; set; } = ReplenishmentStrategy.MinMax;

    /// <summary>Source of replenishment (purchase, transfer, manufacture).</summary>
    public ReplenishmentSource Source { get; set; } = ReplenishmentSource.Purchase;

    /// <summary>Source warehouse for transfers.</summary>
    public Guid? SourceWarehouseId { get; set; }

    /// <summary>Minimum stock quantity — triggers replenishment when stock falls below.</summary>
    public decimal? MinQuantity { get; set; }

    /// <summary>Maximum stock quantity — replenishment target.</summary>
    public decimal? MaxQuantity { get; set; }

    /// <summary>Reorder point — triggers replenishment order.</summary>
    public decimal? ReorderPoint { get; set; }

    /// <summary>Reorder quantity — fixed quantity to order.</summary>
    public decimal? ReorderQuantity { get; set; }

    /// <summary>Safety stock quantity — buffer against variability.</summary>
    public decimal? SafetyStockQuantity { get; set; }

    /// <summary>Economic order quantity (EOQ) if calculated.</summary>
    public decimal? EconomicOrderQuantity { get; set; }

    /// <summary>Days of supply to maintain.</summary>
    public decimal? DaysOfSupply { get; set; }

    /// <summary>Lead time in days for this replenishment source.</summary>
    public int? LeadTimeDays { get; set; }

    /// <summary>Order cycle in days (review period).</summary>
    public int? OrderCycleDays { get; set; }

    /// <summary>Indicates if fractional quantities are allowed.</summary>
    public bool AllowFractionalQuantity { get; set; }

    /// <summary>Rounding multiple for order quantities.</summary>
    public decimal? RoundingMultiple { get; set; }

    /// <summary>Minimum order quantity.</summary>
    public decimal? MinimumOrderQuantity { get; set; }

    /// <summary>Maximum order quantity.</summary>
    public decimal? MaximumOrderQuantity { get; set; }

    /// <summary>Indicates if this rule is active.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Date this rule was last triggered.</summary>
    public DateTime? LastTriggeredAt { get; set; }

    /// <summary>Date replenishment was last generated.</summary>
    public DateTime? LastReplenishmentAt { get; set; }

    // Kanban-specific fields
    /// <summary>Number of Kanban cards in circulation.</summary>
    public int? KanbanCardCount { get; set; }

    /// <summary>Quantity per Kanban card.</summary>
    public decimal? KanbanCardQuantity { get; set; }

    /// <summary>Kanban bin location for empty/full cards.</summary>
    public Guid? KanbanBinId { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Item Item { get; set; } = null!;
}

public enum ReplenishmentStrategy
{
    None = 0,
    MinMax = 1,
    ReorderPoint = 2,
    Kanban = 3,
    MRP = 4,
    Manual = 5,
    VendorManaged = 6,
    DemandDriven = 7
}

public enum ReplenishmentSource
{
    Purchase = 0,
    Transfer = 1,
    Manufacture = 2,
    Subcontract = 3,
    Consignment = 4
}
