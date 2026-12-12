namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Defines the schedule lines for a cycle count plan, specifying which items,
/// bins, or zones should be counted and how frequently.
/// </summary>
public class CycleCountPlanLine : BaseEntity
{
    public Guid CycleCountPlanId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Line number for ordering.</summary>
    public int LineNumber { get; set; }

    /// <summary>ABC classification this line applies to (for Item ABC approach).</summary>
    public ItemAbcClass? AbcClass { get; set; }

    /// <summary>Bin ABC classification (for Bin-based approach).</summary>
    public BinAbcClass? BinAbcClass { get; set; }

    /// <summary>Count interval in days for this classification.</summary>
    public int CountIntervalDays { get; set; } = 90;

    /// <summary>Percentage of items/bins to count per session.</summary>
    public decimal CountPercentPerSession { get; set; } = 100m;

    /// <summary>Specific item group to include.</summary>
    public Guid? ItemGroupId { get; set; }

    /// <summary>Specific storage zone to include.</summary>
    public Guid? StorageZoneId { get; set; }

    /// <summary>Specific warehouse for this line.</summary>
    public Guid? WarehouseId { get; set; }

    /// <summary>Priority order (lower = higher priority).</summary>
    public int Priority { get; set; }

    /// <summary>Description for this plan line.</summary>
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual CycleCountPlan CycleCountPlan { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
