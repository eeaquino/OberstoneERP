namespace OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Production schedule header — groups work orders into a schedulable plan.
/// </summary>
public class ProductionSchedule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Schedule horizon start date.
    /// </summary>
    public DateOnly HorizonStartDate { get; set; }

    /// <summary>
    /// Schedule horizon end date.
    /// </summary>
    public DateOnly HorizonEndDate { get; set; }

    /// <summary>
    /// Status: Draft, Published, Frozen, InProgress, Completed.
    /// </summary>
    public ScheduleStatus Status { get; set; } = ScheduleStatus.Draft;

    /// <summary>
    /// Scheduling strategy: Forward, Backward, Manual.
    /// </summary>
    public SchedulingStrategy Strategy { get; set; } = SchedulingStrategy.Backward;

    /// <summary>
    /// Whether this schedule considers finite capacity.
    /// </summary>
    public bool IsFiniteCapacity { get; set; } = true;

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual ICollection<ProductionScheduleEntry> ScheduleEntries { get; set; } = [];
}

public enum ScheduleStatus
{
    Draft = 0,
    Published = 1,
    Frozen = 2,
    InProgress = 3,
    Completed = 4
}

public enum SchedulingStrategy
{
    Forward = 0,
    Backward = 1,
    Manual = 2
}
