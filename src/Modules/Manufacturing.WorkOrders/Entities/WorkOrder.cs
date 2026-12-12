namespace OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Work Order / Production Order header.
/// Represents a request to manufacture a specific quantity of an assembly item.
/// </summary>
public class WorkOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique work order number (e.g., "WO-2026-0001").
    /// </summary>
    public string WorkOrderNumber { get; set; } = string.Empty;

    /// <summary>
    /// The assembly item being produced (FK to Inventory.Items).
    /// </summary>
    public Guid AssemblyItemId { get; set; }

    /// <summary>
    /// The BOM to use for this work order.
    /// </summary>
    public Guid BillOfMaterialId { get; set; }

    /// <summary>
    /// The routing to use for this work order.
    /// </summary>
    public Guid RoutingHeaderId { get; set; }

    /// <summary>
    /// Quantity ordered/planned to produce.
    /// </summary>
    public decimal OrderQuantity { get; set; }

    /// <summary>
    /// Unit of measure for the order quantity.
    /// </summary>
    public string OrderUom { get; set; } = "EA";

    /// <summary>
    /// Quantity already completed.
    /// </summary>
    public decimal CompletedQuantity { get; set; }

    /// <summary>
    /// Quantity scrapped/rejected.
    /// </summary>
    public decimal ScrappedQuantity { get; set; }

    /// <summary>
    /// Current status of the work order.
    /// </summary>
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Planned;

    /// <summary>
    /// Priority: 1=High, 2=Medium, 3=Low.
    /// </summary>
    public int Priority { get; set; } = 2;

    /// <summary>
    /// Type of work order.
    /// </summary>
    public WorkOrderType OrderType { get; set; } = WorkOrderType.Standard;

    /// <summary>
    /// Target warehouse/site where finished goods are received.
    /// </summary>
    public Guid? ReceiptSiteId { get; set; }

    /// <summary>
    /// Source of demand (e.g., Sales Order ID, MRP Plan ID).
    /// </summary>
    public Guid? SourceDemandId { get; set; }

    /// <summary>
    /// Type of the source demand.
    /// </summary>
    public string? SourceDemandType { get; set; }

    /// <summary>
    /// Scheduled start date/time.
    /// </summary>
    public DateTime ScheduledStartDate { get; set; }

    /// <summary>
    /// Scheduled end/due date/time.
    /// </summary>
    public DateTime ScheduledEndDate { get; set; }

    /// <summary>
    /// Actual start date/time.
    /// </summary>
    public DateTime? ActualStartDate { get; set; }

    /// <summary>
    /// Actual end/completion date/time.
    /// </summary>
    public DateTime? ActualEndDate { get; set; }

    /// <summary>
    /// Person responsible for this work order.
    /// </summary>
    public Guid? SupervisorId { get; set; }

    /// <summary>
    /// External reference (e.g., customer PO number).
    /// </summary>
    public string? ExternalReference { get; set; }

    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Site? ReceiptSite { get; set; }
    public virtual ICollection<WorkOrderOperation> WorkOrderOperations { get; set; } = [];
    public virtual ICollection<WorkOrderComponent> WorkOrderComponents { get; set; } = [];
}

public enum WorkOrderStatus
{
    Planned = 0,
    Released = 1,
    InProgress = 2,
    OnHold = 3,
    Completed = 4,
    Closed = 5,
    Cancelled = 6
}

public enum WorkOrderType
{
    Standard = 0,
    Rework = 1,
    Repair = 2,
    Refurbish = 3,
    Prototype = 4,
    Disassembly = 5
}
