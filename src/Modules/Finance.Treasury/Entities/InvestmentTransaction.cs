namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a transaction against an investment (buy, sell, interest, etc.).
/// </summary>
public class InvestmentTransaction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid InvestmentId { get; set; }
    public string TransactionNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public InvestmentTransactionType TransactionType { get; set; }
    public decimal Amount { get; set; }
    public decimal? FeeAmount { get; set; }
    public decimal? InterestAmount { get; set; }
    public decimal RunningPrincipal { get; set; }
    public Guid? BankAccountId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Reference { get; set; }
    public InvestmentTransactionStatus Status { get; set; } = InvestmentTransactionStatus.Posted;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Investment Investment { get; set; } = null!;
    public virtual BankAccount? BankAccount { get; set; }
}

public enum InvestmentTransactionType
{
    Purchase = 0,
    Sale = 1,
    InterestReceived = 2,
    InterestAccrued = 3,
    Revaluation = 4,
    Fee = 5,
    Transfer = 6,
    Adjustment = 7
}

public enum InvestmentTransactionStatus
{
    Draft = 0,
    Posted = 1,
    Void = 2
}