namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;

/// <summary>
/// Individual counting line within a cycle count session.
/// Each line represents a specific item in a specific bin (or a specific bin to count).
/// For bin-based counting, the bin is the primary entity being counted.
/// </summary>
public class CycleCountSessionLine : BaseEntity
{
    public Guid CycleCountSessionId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Line number.</summary>
    public int LineNumber { get; set; }

    /// <summary>Status of this counting line.</summary>
    public CycleCountLineStatus Status { get; set; } = CycleCountLineStatus.Pending;

    // ── What to count ──

    /// <summary>Bin being counted (primary for bin-based approach).</summary>
    public Guid? StorageBinId { get; set; }

    /// <summary>Item to count (for item-based approach).</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Warehouse.</summary>
    public Guid WarehouseId { get; set; }

    /// <summary>Lot number if counting a specific lot.</summary>
    public Guid? LotId { get; set; }

    /// <summary>Serial number if counting a specific serial.</summary>
    public Guid? SerialId { get; set; }

    // ── Expected (system) values ──

    /// <summary>System expected quantity from inventory records.</summary>
    public decimal SystemQuantity { get; set; }

    /// <summary>System unit cost.</summary>
    public decimal SystemUnitCost { get; set; }

    /// <summary>System inventory value.</summary>
    public decimal SystemValue { get; set; }

    // ── Counted values ──

    /// <summary>First counted quantity.</summary>
    public decimal? CountedQuantity1 { get; set; }

    /// <summary>User who performed first count.</summary>
    public Guid? CountedBy1 { get; set; }

    /// <summary>Date/time of first count.</summary>
    public DateTime? CountedAt1 { get; set; }

    /// <summary>Second counted quantity (for verification/recount).</summary>
    public decimal? CountedQuantity2 { get; set; }

    /// <summary>User who performed second count.</summary>
    public Guid? CountedBy2 { get; set; }

    /// <summary>Date/time of second count.</summary>
    public DateTime? CountedAt2 { get; set; }

    /// <summary>Third counted quantity (if discrepancy persists).</summary>
    public decimal? CountedQuantity3 { get; set; }

    /// <summary>User who performed third count.</summary>
    public Guid? CountedBy3 { get; set; }

    /// <summary>Date/time of third count.</summary>
    public DateTime? CountedAt3 { get; set; }

    /// <summary>Final accepted quantity.</summary>
    public decimal? FinalQuantity { get; set; }

    /// <summary>Final unit cost.</summary>
    public decimal? FinalUnitCost { get; set; }

    /// <summary>Quantity variance (Final - System).</summary>
    public decimal? QuantityVariance { get; set; }

    /// <summary>Value variance.</summary>
    public decimal? ValueVariance { get; set; }

    /// <summary>Variance percentage.</summary>
    public decimal? VariancePercent { get; set; }

    /// <summary>Indicates if this line requires recount.</summary>
    public bool RequiresRecount { get; set; }

    /// <summary>Reason for recount.</summary>
    public string? RecountReason { get; set; }

    /// <summary>Notes entered during counting.</summary>
    public string? CountNotes { get; set; }

    /// <summary>Adjustment reason code.</summary>
    public string? AdjustmentReason { get; set; }

    // Navigation
    public virtual CycleCountSession CycleCountSession { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual StorageBin? StorageBin { get; set; }
}

public enum CycleCountLineStatus
{
    Pending = 0,
    Counting = 1,
    Counted = 2,
    RecountRequired = 3,
    Recounting = 4,
    Verified = 5,
    DiscrepancyAccepted = 6,
    AdjustmentPosted = 7,
    Skipped = 8
}
