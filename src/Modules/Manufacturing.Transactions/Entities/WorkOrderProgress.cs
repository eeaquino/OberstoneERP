namespace OberstoneERP.Modules.Manufacturing.Transactions.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

/// <summary>
/// Work order progress/completion transaction.
/// Records assembly quantities moving through operations or completing.
/// Supports both quantity-complete and scrap reporting at each operation.
/// </summary>
public class WorkOrderProgress : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>
    /// The work order.
    /// </summary>
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// The specific operation reporting progress (null = final completion).
    /// </summary>
    public Guid? WorkOrderOperationId { get; set; }

    /// <summary>
    /// Transaction date/time.
    /// </summary>
    public DateTime TransactionDateTime { get; set; }

    /// <summary>
    /// Employee reporting the progress.
    /// </summary>
    public Guid ReportedBy { get; set; }

    /// <summary>
    /// Type: QuantityComplete, Scrap, Rework, Move, Disassembly.
    /// </summary>
    public ProgressTransactionType TransactionType { get; set; } = ProgressTransactionType.QuantityComplete;

    /// <summary>
    /// Good quantity completed/reported.
    /// </summary>
    public decimal GoodQuantity { get; set; }

    /// <summary>
    /// Scrap/reject quantity.
    /// </summary>
    public decimal ScrapQuantity { get; set; }

    /// <summary>
    /// Reason code for scrap.
    /// </summary>
    public string? ScrapReasonCode { get; set; }

    /// <summary>
    /// Whether the lot/serial was tracked at this progress entry.
    /// </summary>
    public string? LotNumber { get; set; }

    /// <summary>
    /// Whether this progress entry has been posted to inventory.
    /// </summary>
    public bool IsPosted { get; set; }

    public DateTime? PostedAt { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual WorkOrder WorkOrder { get; set; } = null!;
    public virtual WorkOrderOperation? WorkOrderOperation { get; set; }
}

public enum ProgressTransactionType
{
    QuantityComplete = 0,
    Scrap = 1,
    Rework = 2,
    Move = 3,
    Disassembly = 4
}
