namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an imported bank statement for a bank account.
/// Used for automated reconciliation with bank feeds (MT940, CAMT.053, etc.).
/// </summary>
public class BankStatement : BaseEntity
{
    /// <summary>
    /// Company this statement belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Bank account this statement is for.
    /// </summary>
    public Guid BankAccountId { get; set; }

    /// <summary>
    /// Statement number or reference from the bank.
    /// </summary>
    public string StatementNumber { get; set; } = string.Empty;

    /// <summary>
    /// Date of the statement.
    /// </summary>
    public DateTime StatementDate { get; set; }

    /// <summary>
    /// Beginning balance per the statement.
    /// </summary>
    public decimal BeginningBalance { get; set; }

    /// <summary>
    /// Ending balance per the statement.
    /// </summary>
    public decimal EndingBalance { get; set; }

    /// <summary>
    /// Total deposits on the statement.
    /// </summary>
    public decimal TotalDeposits { get; set; }

    /// <summary>
    /// Total withdrawals on the statement.
    /// </summary>
    public decimal TotalWithdrawals { get; set; }

    /// <summary>
    /// Import source (e.g., manual, MT940, CAMT.053, CSV).
    /// </summary>
    public BankStatementImportSource ImportSource { get; set; } = BankStatementImportSource.Manual;

    /// <summary>
    /// Original file name if imported from file.
    /// </summary>
    public string? OriginalFileName { get; set; }

    /// <summary>
    /// Status of the statement.
    /// </summary>
    public BankStatementStatus Status { get; set; } = BankStatementStatus.Pending;

    /// <summary>
    /// Date the statement was fully reconciled.
    /// </summary>
    public DateTime? ReconciledDate { get; set; }

    /// <summary>
    /// User who performed the reconciliation.
    /// </summary>
    public Guid? ReconciledBy { get; set; }

    /// <summary>
    /// Notes about the statement.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual ICollection<BankStatementLine> Lines { get; set; } = [];
}

public enum BankStatementImportSource
{
    Manual = 0,
    MT940 = 1,
    CAMT053 = 2,
    CSV = 3,
    OFX = 4,
    QFX = 5,
    BAI2 = 6,
    API = 7,
    Other = 99
}

public enum BankStatementStatus
{
    Pending = 0,
    PartiallyReconciled = 1,
    Reconciled = 2,
    Void = 3
}