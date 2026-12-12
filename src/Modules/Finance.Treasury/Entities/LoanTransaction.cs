namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an actual transaction against a loan (drawdown, repayment, interest payment, etc.).
/// </summary>
public class LoanTransaction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid LoanId { get; set; }
    public string TransactionNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public LoanTransactionType TransactionType { get; set; }
    public decimal Amount { get; set; }
    public decimal PrincipalComponent { get; set; }
    public decimal InterestComponent { get; set; }
    public decimal? FeeComponent { get; set; }
    public decimal RunningPrincipal { get; set; }
    public Guid? BankAccountId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public Guid? ScheduleLineId { get; set; }
    public string? Reference { get; set; }
    public LoanTransactionStatus Status { get; set; } = LoanTransactionStatus.Posted;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Loan Loan { get; set; } = null!;
    public virtual BankAccount? BankAccount { get; set; }
    public virtual LoanScheduleLine? ScheduleLine { get; set; }
}

public enum LoanTransactionType
{
    Drawdown = 0,
    Repayment = 1,
    InterestPayment = 2,
    Fee = 3,
    CapitalizedInterest = 4,
    Adjustment = 5,
    Restructuring = 6
}

public enum LoanTransactionStatus
{
    Draft = 0,
    Posted = 1,
    Void = 2
}