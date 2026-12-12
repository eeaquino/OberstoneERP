namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a scheduled payment line in a loan amortization schedule.
/// </summary>
public class LoanScheduleLine : BaseEntity
{
    public Guid LoanId { get; set; }
    public int InstallmentNumber { get; set; }
    public DateTime DueDate { get; set; }
    public decimal BeginningPrincipal { get; set; }
    public decimal ScheduledPayment { get; set; }
    public decimal InterestAmount { get; set; }
    public decimal PrincipalAmount { get; set; }
    public decimal EndingPrincipal { get; set; }
    public decimal CumulativeInterest { get; set; }
    public LoanScheduleLineStatus Status { get; set; } = LoanScheduleLineStatus.Pending;
    public DateTime? ActualPaymentDate { get; set; }
    public decimal? ActualPaymentAmount { get; set; }
    public Guid? LoanTransactionId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Loan Loan { get; set; } = null!;
    public virtual LoanTransaction? LoanTransaction { get; set; }
}

public enum LoanScheduleLineStatus
{
    Pending = 0,
    Paid = 1,
    PartiallyPaid = 2,
    Overdue = 3,
    Waived = 4
}