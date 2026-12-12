namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a physical inventory counting session within a physical inventory plan.
/// Similar to cycle count session but for full physical inventory.
/// </summary>
public class PhysicalInventorySession : BaseEntity
{
    public Guid PhysicalInventoryPlanId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Session number.</summary>
    public string SessionNumber { get; set; } = string.Empty;

    public PhysicalInventorySessionStatus Status { get; set; } = PhysicalInventorySessionStatus.Draft;

    public DateTime CreatedDate { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? PostedAt { get; set; }

    /// <summary>Storage zone being counted (if zoned approach).</summary>
    public Guid? StorageZoneId { get; set; }

    public Guid WarehouseId { get; set; }

    /// <summary>Assigned counter.</summary>
    public Guid? AssignedToUserId { get; set; }

    public int TotalLines { get; set; }
    public int LinesCounted { get; set; }
    public int LinesWithDiscrepancy { get; set; }
    public decimal TotalVarianceValue { get; set; }

    public string? Notes { get; set; }

    // Navigation
    public virtual PhysicalInventoryPlan PhysicalInventoryPlan { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<PhysicalInventoryLine> Lines { get; set; } = [];
}

public enum PhysicalInventorySessionStatus
{
    Draft = 0,
    InProgress = 1,
    Completed = 2,
    Reviewed = 3,
    Approved = 4,
    Posted = 5,
    Cancelled = 6
}
