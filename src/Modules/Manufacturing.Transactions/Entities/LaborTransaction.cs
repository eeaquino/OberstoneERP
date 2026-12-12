namespace OberstoneERP.Modules.Manufacturing.Transactions.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

/// <summary>
/// Labor transaction — records an employee clocking in/out of a work order operation.
/// Used for time tracking, attendance, and labor costing.
/// </summary>
public class LaborTransaction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// The employee performing the labor (FK to HR.Employees).
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The work order being worked on.
    /// </summary>
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// The specific operation being performed.
    /// </summary>
    public Guid? WorkOrderOperationId { get; set; }

    /// <summary>
    /// The resource used (for machine tracking as well).
    /// </summary>
    public Guid? ResourceId { get; set; }

    /// <summary>
    /// Type: ClockIn, ClockOut, BreakStart, BreakEnd, Indirect, Setup.
    /// </summary>
    public LaborTransactionType TransactionType { get; set; } = LaborTransactionType.ClockIn;

    /// <summary>
    /// Date/time of the transaction.
    /// </summary>
    public DateTime TransactionDateTime { get; set; }

    /// <summary>
    /// Hours associated with this transaction (calculated from clock in/out pairs).
    /// For direct clock events this is 0; the paired summary record holds the duration.
    /// </summary>
    public decimal Hours { get; set; }

    /// <summary>
    /// Labor rate per hour (at time of transaction for costing).
    /// </summary>
    public decimal LaborRatePerHour { get; set; }

    /// <summary>
    /// Total labor cost = Hours * LaborRatePerHour.
    /// </summary>
    public decimal TotalLaborCost { get; set; }

    /// <summary>
    /// Quantity of assemblies reported as good during this labor session.
    /// </summary>
    public decimal QuantityCompleted { get; set; }

    /// <summary>
    /// Quantity scrapped during this labor session.
    /// </summary>
    public decimal QuantityScrapped { get; set; }

    /// <summary>
    /// Scrap reason code.
    /// </summary>
    public string? ScrapReasonCode { get; set; }

    /// <summary>
    /// Whether this transaction has been posted to payroll/costing.
    /// </summary>
    public bool IsPosted { get; set; }

    public DateTime? PostedAt { get; set; }

    /// <summary>
    /// Activity code for indirect labor (e.g., "MAINTENANCE", "TRAINING").
    /// </summary>
    public string? ActivityCode { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual WorkOrder WorkOrder { get; set; } = null!;
    public virtual WorkOrderOperation? WorkOrderOperation { get; set; }
    public virtual Resource? Resource { get; set; }
}

public enum LaborTransactionType
{
    ClockIn = 0,
    ClockOut = 1,
    BreakStart = 2,
    BreakEnd = 3,
    Indirect = 4,
    Setup = 5
}
