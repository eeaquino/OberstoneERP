namespace OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

/// <summary>
/// Links a work order (or operation) to a specific time slot in a production schedule.
/// </summary>
public class ProductionScheduleEntry : BaseEntity
{
    public Guid ProductionScheduleId { get; set; }

    /// <summary>
    /// The work order being scheduled.
    /// </summary>
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// Optional specific operation being scheduled (null = whole work order).
    /// </summary>
    public Guid? WorkOrderOperationId { get; set; }

    /// <summary>
    /// The resource assigned to this entry.
    /// </summary>
    public Guid ResourceId { get; set; }

    /// <summary>
    /// Planned start date/time.
    /// </summary>
    public DateTime PlannedStart { get; set; }

    /// <summary>
    /// Planned end date/time.
    /// </summary>
    public DateTime PlannedEnd { get; set; }

    /// <summary>
    /// Actual start date/time.
    /// </summary>
    public DateTime? ActualStart { get; set; }

    /// <summary>
    /// Actual end date/time.
    /// </summary>
    public DateTime? ActualEnd { get; set; }

    /// <summary>
    /// Status of this schedule entry.
    /// </summary>
    public ScheduleEntryStatus Status { get; set; } = ScheduleEntryStatus.Planned;

    /// <summary>
    /// Sequence within the schedule for tie-breaking.
    /// </summary>
    public int Sequence { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ProductionSchedule ProductionSchedule { get; set; } = null!;
    public virtual WorkOrder WorkOrder { get; set; } = null!;
    public virtual WorkOrderOperation? WorkOrderOperation { get; set; }
    public virtual Resource Resource { get; set; } = null!;
}

public enum ScheduleEntryStatus
{
    Planned = 0,
    Dispatched = 1,
    Setup = 2,
    Running = 3,
    Completed = 4,
    Delayed = 5,
    Cancelled = 6
}
