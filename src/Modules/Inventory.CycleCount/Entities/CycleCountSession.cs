namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a cycle count session — an instance of a cycle count plan execution.
/// A session contains the list of items or bins to be counted and tracks the progress.
/// </summary>
public class CycleCountSession : BaseEntity
{
    public Guid CycleCountPlanId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Session number (auto-generated).</summary>
    public string SessionNumber { get; set; } = string.Empty;

    /// <summary>Current status of the session.</summary>
    public CycleCountSessionStatus Status { get; set; } = CycleCountSessionStatus.Draft;

    /// <summary>Date the session was created.</summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>Scheduled count date.</summary>
    public DateTime ScheduledDate { get; set; }

    /// <summary>Date counting actually started.</summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>Date counting was completed.</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Date adjustments were posted.</summary>
    public DateTime? PostedAt { get; set; }

    /// <summary>Warehouse being counted.</summary>
    public Guid WarehouseId { get; set; }

    /// <summary>User assigned to count.</summary>
    public Guid? AssignedToUserId { get; set; }

    /// <summary>User who started the count.</summary>
    public Guid? StartedByUserId { get; set; }

    /// <summary>User who completed the count.</summary>
    public Guid? CompletedByUserId { get; set; }

    /// <summary>Total lines to count.</summary>
    public int TotalLines { get; set; }

    /// <summary>Lines counted so far.</summary>
    public int LinesCounted { get; set; }

    /// <summary>Lines with discrepancy.</summary>
    public int LinesWithDiscrepancy { get; set; }

    /// <summary>Lines requiring recount.</summary>
    public int LinesRequiringRecount { get; set; }

    /// <summary>Total absolute variance value.</summary>
    public decimal TotalVarianceValue { get; set; }

    /// <summary>Notes for the session.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual CycleCountPlan CycleCountPlan { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<CycleCountSessionLine> SessionLines { get; set; } = [];
}

public enum CycleCountSessionStatus
{
    Draft = 0,
    Scheduled = 1,
    InProgress = 2,
    Completed = 3,
    InReview = 4,
    Approved = 5,
    Posted = 6,
    Cancelled = 7
}
