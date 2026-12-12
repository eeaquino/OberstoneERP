namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a transaction in a petty cash account.
/// </summary>
public class PettyCashTransaction : BaseEntity
{
    /// <summary>
    /// Petty cash account this transaction belongs to.
    /// </summary>
    public Guid PettyCashAccountId { get; set; }

    /// <summary>
    /// Unique transaction number.
    /// </summary>
    public string TransactionNumber { get; set; } = string.Empty;

    /// <summary>
    /// Date of the transaction.
    /// </summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>
    /// Type of transaction.
    /// </summary>
    public PettyCashTransactionType TransactionType { get; set; }

    /// <summary>
    /// Description of the transaction.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Receipt reference.
    /// </summary>
    public string? ReceiptNumber { get; set; }

    /// <summary>
    /// Amount of the transaction.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// General ledger account for the expense.
    /// </summary>
    public Guid? ExpenseAccountId { get; set; }

    /// <summary>
    /// Payee name.
    /// </summary>
    public string? Payee { get; set; }

    /// <summary>
    /// Status of the transaction.
    /// </summary>
    public PettyCashTransactionStatus Status { get; set; } = PettyCashTransactionStatus.Draft;

    /// <summary>
    /// Associated journal entry ID.
    /// </summary>
    public Guid? JournalEntryId { get; set; }

    /// <summary>
    /// Notes about the transaction.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual PettyCashAccount PettyCashAccount { get; set; } = null!;
    public virtual Account? ExpenseAccount { get; set; }
}

public enum PettyCashTransactionType
{
    Disbursement = 0,
    Replenishment = 1,
    Adjustment = 2,
    InitialFunding = 3
}

public enum PettyCashTransactionStatus
{
    Draft = 0,
    Posted = 1,
    Void = 2
}