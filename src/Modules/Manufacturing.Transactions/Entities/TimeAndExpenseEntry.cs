namespace OberstoneERP.Modules.Manufacturing.Transactions.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

/// <summary>
/// Time and expense entry — used for capturing direct/indirect labor time and
/// out-of-pocket expenses charged to a work order. This provides a more
/// traditional timesheet-style entry vs the clock-in/out model.
/// </summary>
public class TimeAndExpenseEntry : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// The work order this entry is charged to.
    /// </summary>
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// Optional specific operation.
    /// </summary>
    public Guid? WorkOrderOperationId { get; set; }

    /// <summary>
    /// The employee who performed the work.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// Entry type: Time, Expense, Overtime, Travel, Material.
    /// </summary>
    public EntryType Type { get; set; } = EntryType.Time;

    /// <summary>
    /// Date the work was performed or expense incurred.
    /// </summary>
    public DateOnly EntryDate { get; set; }

    /// <summary>
    /// Hours worked (for Time/Overtime entries).
    /// </summary>
    public decimal Hours { get; set; }

    /// <summary>
    /// Hourly rate for this entry.
    /// </summary>
    public decimal HourlyRate { get; set; }

    /// <summary>
    /// Total amount (Hours * HourlyRate for time, or expense amount).
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Cost center or account to charge.
    /// </summary>
    public Guid? CostCenterId { get; set; }

    /// <summary>
    /// GL account for expense posting.
    /// </summary>
    public Guid? GLAccountId { get; set; }

    /// <summary>
    /// Status: Draft, Submitted, Approved, Rejected, Posted.
    /// </summary>
    public TimeExpenseStatus Status { get; set; } = TimeExpenseStatus.Draft;

    /// <summary>
    /// Who approved this entry.
    /// </summary>
    public Guid? ApprovedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }

    public string? Description { get; set; }

    /// <summary>
    /// Whether this entry has been posted to payroll/GL.
    /// </summary>
    public bool IsPosted { get; set; }

    public DateTime? PostedAt { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual WorkOrder WorkOrder { get; set; } = null!;
    public virtual WorkOrderOperation? WorkOrderOperation { get; set; }
}

public enum EntryType
{
    Time = 0,
    Overtime = 1,
    Expense = 2,
    Travel = 3,
    Material = 4
}

public enum TimeExpenseStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    Posted = 4
}
