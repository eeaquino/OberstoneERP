namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a single line within an imported bank statement.
/// Each line can be matched to system transactions during reconciliation.
/// </summary>
public class BankStatementLine : BaseEntity
{
    /// <summary>
    /// Bank statement this line belongs to.
    /// </summary>
    public Guid BankStatementId { get; set; }

    /// <summary>
    /// Line number within the statement.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Date of the transaction.
    /// </summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>
    /// Value/clearing date.
    /// </summary>
    public DateTime? ValueDate { get; set; }

    /// <summary>
    /// Type of transaction.
    /// </summary>
    public BankStatementLineType LineType { get; set; }

    /// <summary>
    /// Reference from the bank statement line.
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Description from the bank statement.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Payee or payer name.
    /// </summary>
    public string? PayeePayer { get; set; }

    /// <summary>
    /// Deposit/credit amount.
    /// </summary>
    public decimal DepositAmount { get; set; }

    /// <summary>
    /// Withdrawal/debit amount.
    /// </summary>
    public decimal WithdrawalAmount { get; set; }

    /// <summary>
    /// Running balance after this line.
    /// </summary>
    public decimal RunningBalance { get; set; }

    /// <summary>
    /// Match status for auto-reconciliation.
    /// </summary>
    public BankStatementLineMatchStatus MatchStatus { get; set; } = BankStatementLineMatchStatus.Unmatched;

    /// <summary>
    /// Matched bank transaction ID.
    /// </summary>
    public Guid? MatchedBankTransactionId { get; set; }

    /// <summary>
    /// Match confidence level (0-100) for automated matching.
    /// </summary>
    public decimal? MatchConfidence { get; set; }

    /// <summary>
    /// Suggested match details for manual review.
    /// </summary>
    public string? SuggestedMatchNotes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual BankStatement BankStatement { get; set; } = null!;
    public virtual BankTransaction? MatchedBankTransaction { get; set; }
}

public enum BankStatementLineType
{
    Deposit = 0,
    Withdrawal = 1,
    Check = 2,
    Transfer = 3,
    Fee = 4,
    Interest = 5,
    Adjustment = 6,
    Other = 99
}

public enum BankStatementLineMatchStatus
{
    Unmatched = 0,
    Suggested = 1,
    Matched = 2,
    Disputed = 3,
    Ignored = 4
}