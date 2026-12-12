namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a cycle count plan that specifies the counting strategy, frequency,
/// and scope. Supports both item-based (ABC) and bin-based counting approaches.
/// </summary>
public class CycleCountPlan : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Plan code/name.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of the plan.</summary>
    public string? Description { get; set; }

    /// <summary>Type of cycle counting approach.</summary>
    public CycleCountApproach Approach { get; set; } = CycleCountApproach.ItemAbc;

    /// <summary>Scope: which warehouses are included.</summary>
    public Guid? WarehouseId { get; set; }

    /// <summary>Scope: which site is included (null = all sites).</summary>
    public Guid? SiteId { get; set; }

    /// <summary>Indicates if item groups filter is used.</summary>
    public Guid? ItemGroupId { get; set; }

    /// <summary>How often the plan runs (e.g., daily, weekly).</summary>
    public CycleCountFrequency Frequency { get; set; } = CycleCountFrequency.Weekly;

    /// <summary>Day of week for weekly plans.</summary>
    public DayOfWeek? WeeklyDay { get; set; }

    /// <summary>Day of month for monthly plans (1-28).</summary>
    public int? MonthlyDay { get; set; }

    /// <summary>Maximum number of items/bins to count per session.</summary>
    public int MaxCountPerSession { get; set; } = 50;

    /// <summary>Tolerance percentage before recount is required.</summary>
    public decimal TolerancePercent { get; set; } = 0m;

    /// <summary>Tolerance quantity before recount is required.</summary>
    public decimal? ToleranceQuantity { get; set; }

    /// <summary>Indicates if zero-quantity records should be counted.</summary>
    public bool CountZeroQuantity { get; set; } = true;

    /// <summary>Indicates if negative inventory should be counted.</summary>
    public bool CountNegativeInventory { get; set; } = true;

    /// <summary>Indicates if blocked bins should be included.</summary>
    public bool IncludeBlockedBins { get; set; }

    /// <summary>Indicates if lot-tracked items should be included.</summary>
    public bool IncludeLotTracked { get; set; } = true;

    /// <summary>Indicates if serial-tracked items should be included.</summary>
    public bool IncludeSerialTracked { get; set; } = true;

    /// <summary>Number of days since last count to include a bin/item.</summary>
    public int? DaysSinceLastCount { get; set; }

    /// <summary>Auto-approve adjustments within tolerance.</summary>
    public bool AutoApproveWithinTolerance { get; set; } = true;

    /// <summary>Auto-post adjustments after approval.</summary>
    public bool AutoPostAdjustments { get; set; }

    /// <summary>Next scheduled run date.</summary>
    public DateTime? NextScheduledDate { get; set; }

    /// <summary>Last execution date.</summary>
    public DateTime? LastExecutedAt { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<CycleCountPlanLine> PlanLines { get; set; } = [];
    public virtual ICollection<CycleCountSession> Sessions { get; set; } = [];
}

public enum CycleCountApproach
{
    /// <summary>Traditional ABC classification by item value/frequency.</summary>
    ItemAbc = 0,

    /// <summary>Count by bin/location - ensures every bin is counted periodically.</summary>
    BinBased = 1,

    /// <summary>Hybrid: ABC items within bin-based schedule.</summary>
    Hybrid = 2,

    /// <summary>Random sampling of items across warehouse.</summary>
    RandomSampling = 3,

    /// <summary>Count when transactions occur (cycle count on movement).</summary>
    TransactionBased = 4
}

public enum CycleCountFrequency
{
    Daily = 0,
    Weekly = 1,
    BiWeekly = 2,
    Monthly = 3,
    Quarterly = 4,
    SemiAnnually = 5,
    Annually = 6,
    Continuous = 7,
    Custom = 8
}
