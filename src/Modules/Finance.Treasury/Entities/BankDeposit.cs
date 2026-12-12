namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a batch deposit slip where multiple customer payments,
/// checks, or cash items are deposited together at the bank.
/// </summary>
public class BankDeposit : BaseEntity
{
    /// <summary>
    /// Company this deposit belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Bank account where funds were deposited.
    /// </summary>
    public Guid BankAccountId { get; set; }

    /// <summary>
    /// Unique deposit number.
    /// </summary>
    public string DepositNumber { get; set; } = string.Empty;

    /// <summary>
    /// Date of the deposit.
    /// </summary>
    public DateTime DepositDate { get; set; }

    /// <summary>
    /// Reference or description.
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Currency ID.
    /// </summary>
    public Guid CurrencyId { get; set; }

    /// <summary>
    /// Total cash amount deposited.
    /// </summary>
    public decimal CashAmount { get; set; }

    /// <summary>
    /// Total check amount deposited.
    /// </summary>
    public decimal CheckAmount { get; set; }

    /// <summary>
    /// Total deposit amount (cash + checks).
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Number of items (checks + cash entries).
    /// </summary>
    public int ItemCount { get; set; }

    /// <summary>
    /// Status of the deposit.
    /// </summary>
    public BankDepositStatus Status { get; set; } = BankDepositStatus.Draft;

    /// <summary>
    /// Associated bank transaction ID after the deposit clears.
    /// </summary>
    public Guid? BankTransactionId { get; set; }

    /// <summary>
    /// Associated journal entry ID.
    /// </summary>
    public Guid? JournalEntryId { get; set; }

    /// <summary>
    /// Notes about the deposit.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual BankTransaction? BankTransaction { get; set; }
    public virtual ICollection<BankDepositLine> Lines { get; set; } = [];
}

public enum BankDepositStatus
{
    Draft = 0,
    Deposited = 1,
    Posted = 2,
    Cleared = 3,
    Void = 4
}