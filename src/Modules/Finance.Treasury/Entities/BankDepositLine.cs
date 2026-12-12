namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a single item within a bank deposit batch.
/// Each line corresponds to a customer payment or cash receipt.
/// </summary>
public class BankDepositLine : BaseEntity
{
    /// <summary>
    /// Bank deposit this line belongs to.
    /// </summary>
    public Guid BankDepositId { get; set; }

    /// <summary>
    /// Line number within the deposit.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Type of item being deposited.
    /// </summary>
    public BankDepositLineType LineType { get; set; }

    /// <summary>
    /// Reference (e.g., check number, transaction ID).
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Payer name.
    /// </summary>
    public string? PayerName { get; set; }

    /// <summary>
    /// Amount for this line item.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Associated customer payment ID if this is a payment deposit.
    /// </summary>
    public Guid? CustomerPaymentId { get; set; }

    /// <summary>
    /// Notes about this line item.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual BankDeposit BankDeposit { get; set; } = null!;
}

public enum BankDepositLineType
{
    Cash = 0,
    Check = 1,
    MoneyOrder = 2,
    CreditCardBatch = 3,
    WireTransfer = 4,
    ACH = 5,
    Other = 99
}