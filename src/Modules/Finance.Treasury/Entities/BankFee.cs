namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a bank fee charged to a bank account.
/// Tracks fee types for analysis and cost control.
/// </summary>
public class BankFee : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid BankAccountId { get; set; }
    public string FeeNumber { get; set; } = string.Empty;
    public DateTime FeeDate { get; set; }
    public BankFeeType FeeType { get; set; }
    public decimal Amount { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1;
    public decimal FunctionalAmount { get; set; }
    public Guid? ExpenseAccountId { get; set; }
    public Guid? BankTransactionId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Description { get; set; }
    public BankFeeStatus Status { get; set; } = BankFeeStatus.Posted;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual Account? ExpenseAccount { get; set; }
    public virtual BankTransaction? BankTransaction { get; set; }
}

public enum BankFeeType
{
    MonthlyServiceCharge = 0,
    TransactionFee = 1,
    OverdraftFee = 2,
    WireFee = 3,
    ReturnedItemFee = 4,
    StopPaymentFee = 5,
    ATM_Fee = 6,
    InternationalFee = 7,
    CreditCardProcessingFee = 8,
    AccountAnalysisFee = 9,
    Other = 99
}

public enum BankFeeStatus
{
    Draft = 0,
    Posted = 1,
    Void = 2
}