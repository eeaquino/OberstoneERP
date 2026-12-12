namespace OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

/// <summary>
/// An operation within a work order, derived from the routing.
/// Tracks actual execution details vs planned.
/// </summary>
public class WorkOrderOperation : BaseEntity
{
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// The routing operation this is derived from.
    /// </summary>
    public Guid RoutingOperationId { get; set; }

    /// <summary>
    /// Sequence number matching the routing.
    /// </summary>
    public int OperationSequence { get; set; }

    /// <summary>
    /// The work center assigned to this operation.
    /// </summary>
    public Guid WorkCenterId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Planned setup time in hours.
    /// </summary>
    public decimal PlannedSetupHours { get; set; }

    /// <summary>
    /// Planned run time in hours for the full order quantity.
    /// </summary>
    public decimal PlannedRunHours { get; set; }

    /// <summary>
    /// Planned total hours (setup + run + queue + wait + move).
    /// </summary>
    public decimal PlannedTotalHours { get; set; }

    /// <summary>
    /// Actual setup hours logged.
    /// </summary>
    public decimal ActualSetupHours { get; set; }

    /// <summary>
    /// Actual run hours logged.
    /// </summary>
    public decimal ActualRunHours { get; set; }

    /// <summary>
    /// Scheduled start for this specific operation.
    /// </summary>
    public DateTime ScheduledStartDate { get; set; }

    /// <summary>
    /// Scheduled end for this specific operation.
    /// </summary>
    public DateTime ScheduledEndDate { get; set; }

    /// <summary>
    /// Actual start.
    /// </summary>
    public DateTime? ActualStartDate { get; set; }

    /// <summary>
    /// Actual end.
    /// </summary>
    public DateTime? ActualEndDate { get; set; }

    /// <summary>
    /// Status of this operation.
    /// </summary>
    public WorkOrderOperationStatus Status { get; set; } = WorkOrderOperationStatus.Pending;

    /// <summary>
    /// Quantity completed through this operation.
    /// </summary>
    public decimal CompletedQuantity { get; set; }

    /// <summary>
    /// Quantity scrapped at this operation.
    /// </summary>
    public decimal ScrappedQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual WorkOrder WorkOrder { get; set; } = null!;
    public virtual WorkCenter WorkCenter { get; set; } = null!;
}

public enum WorkOrderOperationStatus
{
    Pending = 0,
    Queued = 1,
    Setup = 2,
    Running = 3,
    OnHold = 4,
    Completed = 5,
    Cancelled = 6
}
