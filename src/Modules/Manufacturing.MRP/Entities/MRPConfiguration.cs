namespace OberstoneERP.Modules.Manufacturing.MRP.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// MRP configuration per item at a company/site level.
/// Defines planning parameters: lead times, lot sizing, safety stock, etc.
/// </summary>
public class MRPConfiguration : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// The item this MRP config applies to (FK to Inventory.Items).
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Planning method: MRP, ReorderPoint, MinMax, Kanban, Manual.
    /// </summary>
    public PlanningMethod PlanningMethod { get; set; } = PlanningMethod.MRP;

    /// <summary>
    /// Source of supply: Manufactured, Purchased, Transferred, Subcontracted.
    /// </summary>
    public SupplySource SupplySource { get; set; } = SupplySource.Manufactured;

    /// <summary>
    /// Lot sizing rule: LotForLot, FixedOrderQuantity, PeriodOrderQuantity, etc.
    /// </summary>
    public LotSizingRule LotSizingRule { get; set; } = LotSizingRule.LotForLot;

    /// <summary>
    /// Fixed order quantity (when LotSizingRule = FixedOrderQuantity).
    /// </summary>
    public decimal FixedOrderQuantity { get; set; }

    /// <summary>
    /// Minimum order quantity.
    /// </summary>
    public decimal MinimumOrderQuantity { get; set; }

    /// <summary>
    /// Maximum order quantity.
    /// </summary>
    public decimal MaximumOrderQuantity { get; set; } = 999999999999.999999m; // decimal(18,6) storage maximum

    /// <summary>
    /// Order multiple quantity (round orders to this multiple).
    /// </summary>
    public decimal OrderMultipleQuantity { get; set; } = 1m;

    /// <summary>
    /// Period of supply in days (when LotSizingRule = PeriodOrderQuantity).
    /// </summary>
    public int PeriodOfSupplyDays { get; set; }

    /// <summary>
    /// Manufacturing lead time in days.
    /// </summary>
    public int ManufacturingLeadTimeDays { get; set; }

    /// <summary>
    /// Purchasing lead time in days.
    /// </summary>
    public int PurchasingLeadTimeDays { get; set; }

    /// <summary>
    /// Safety stock quantity.
    /// </summary>
    public decimal SafetyStockQuantity { get; set; }

    /// <summary>
    /// Reorder point quantity.
    /// </summary>
    public decimal ReorderPointQuantity { get; set; }

    /// <summary>
    /// Maximum stock level.
    /// </summary>
    public decimal MaximumStockQuantity { get; set; }

    /// <summary>
    /// Minimum remaining shelf life in days.
    /// </summary>
    public int MinimumShelfLifeDays { get; set; }

    /// <summary>
    /// Planning time fence in days (inside = frozen, outside = planned).
    /// </summary>
    public int PlanningTimeFenceDays { get; set; }

    /// <summary>
    /// BOM to use for MRP explosion.
    /// </summary>
    public Guid? PreferredBOMId { get; set; }

    /// <summary>
    /// Routing to use for MRP lead time calculations.
    /// </summary>
    public Guid? PreferredRoutingId { get; set; }

    /// <summary>
    /// Primary planner/buyer responsible for this item.
    /// </summary>
    public Guid? PlannerId { get; set; }

    /// <summary>
    /// Whether MRP will plan this item.
    /// </summary>
    public bool IsMRPPlanned { get; set; } = true;

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
}

public enum PlanningMethod
{
    MRP = 0,
    ReorderPoint = 1,
    MinMax = 2,
    Kanban = 3,
    Manual = 4
}

public enum SupplySource
{
    Manufactured = 0,
    Purchased = 1,
    Transferred = 2,
    Subcontracted = 3
}

public enum LotSizingRule
{
    LotForLot = 0,
    FixedOrderQuantity = 1,
    PeriodOrderQuantity = 2,
    EconomicOrderQuantity = 3,
    MinMax = 4
}
