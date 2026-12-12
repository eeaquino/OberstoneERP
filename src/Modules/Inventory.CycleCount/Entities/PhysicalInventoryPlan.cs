namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a full physical inventory count plan.
/// Unlike cycle counts which are periodic/rotating, physical inventory counts
/// count everything in a warehouse at a single point in time.
/// </summary>
public class PhysicalInventoryPlan : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Plan code.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Warehouse to count.</summary>
    public Guid WarehouseId { get; set; }

    /// <summary>Site.</summary>
    public Guid SiteId { get; set; }

    /// <summary>Type of physical inventory.</summary>
    public PhysicalInventoryType InventoryType { get; set; } = PhysicalInventoryType.Full;

    /// <summary>Scheduled start date.</summary>
    public DateTime ScheduledStartDate { get; set; }

    /// <summary>Scheduled end date.</summary>
    public DateTime ScheduledEndDate { get; set; }

    /// <summary>Freeze date/time — inventory transactions are blocked after this.</summary>
    public DateTime? FreezeDateTime { get; set; }

    /// <summary>Indicates if inventory is frozen during count.</summary>
    public bool FreezeInventory { get; set; } = true;

    /// <summary>Status of the physical inventory.</summary>
    public PhysicalInventoryStatus Status { get; set; } = PhysicalInventoryStatus.Draft;

    /// <summary>Indicates if tags should be used for counting.</summary>
    public bool UseTags { get; set; }

    /// <summary>Number of tags generated.</summary>
    public int? TagCount { get; set; }

    /// <summary>Tolerance percent before recount.</summary>
    public decimal TolerancePercent { get; set; } = 0m;

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<PhysicalInventorySession> Sessions { get; set; } = [];
}

public enum PhysicalInventoryType
{
    Full = 0,
    ByZone = 1,
    ByItemGroup = 2,
    ByAbcClass = 3,
    SpotCheck = 4
}

public enum PhysicalInventoryStatus
{
    Draft = 0,
    Scheduled = 1,
    Frozen = 2,
    InProgress = 3,
    Completed = 4,
    InReview = 5,
    Approved = 6,
    Posted = 7,
    Cancelled = 8
}
