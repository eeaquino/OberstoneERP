namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a short-term or long-term investment holding.
/// Tracks the investment principal, interest, and fair value.
/// </summary>
public class Investment : BaseEntity
{
    /// <summary>
    /// Company this investment belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Unique investment number.
    /// </summary>
    public string InvestmentNumber { get; set; } = string.Empty;

    /// <summary>
    /// Name or description of the investment.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Type of investment.
    /// </summary>
    public InvestmentType InvestmentType { get; set; }

    /// <summary>
    /// Counterparty/institution name.
    /// </summary>
    public string? Counterparty { get; set; }

    /// <summary>
    /// Currency ID.
    /// </summary>
    public Guid CurrencyId { get; set; }

    /// <summary>
    /// Original principal amount.
    /// </summary>
    public decimal PrincipalAmount { get; set; }

    /// <summary>
    /// Annual interest rate (percentage).
    /// </summary>
    public decimal InterestRate { get; set; }

    /// <summary>
    /// Current market/fair value.
    /// </summary>
    public decimal CurrentValue { get; set; }

    /// <summary>
    /// Total accrued interest.
    /// </summary>
    public decimal AccruedInterest { get; set; }

    /// <summary>
    /// Investment start date.
    /// </summary>
    public DateTime StartDate { get; set; }

    /// <summary>
    /// Maturity date.
    /// </summary>
    public DateTime? MaturityDate { get; set; }

    /// <summary>
    /// General ledger account ID.
    /// </summary>
    public Guid GLAccountId { get; set; }

    /// <summary>
    /// Interest income account ID.
    /// </summary>
    public Guid? InterestIncomeAccountId { get; set; }

    /// <summary>
    /// Unrealized gain/loss account ID.
    /// </summary>
    public Guid? UnrealizedGainLossAccountId { get; set; }

    /// <summary>
    /// Classification of the investment.
    /// </summary>
    public InvestmentClassification Classification { get; set; } = InvestmentClassification.HeldToMaturity;

    /// <summary>
    /// Status of the investment.
    /// </summary>
    public InvestmentStatus Status { get; set; } = InvestmentStatus.Active;

    /// <summary>
    /// Notes about the investment.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual Account GLAccount { get; set; } = null!;
    public virtual Account? InterestIncomeAccount { get; set; }
    public virtual Account? UnrealizedGainLossAccount { get; set; }
    public virtual ICollection<InvestmentTransaction> Transactions { get; set; } = [];
}

public enum InvestmentType
{
    CertificateOfDeposit = 0,
    TreasuryBill = 1,
    Bond = 2,
    MoneyMarketFund = 3,
    CommercialPaper = 4,
    MutualFund = 5,
    Equity = 6,
    Other = 99
}

public enum InvestmentClassification
{
    HeldToMaturity = 0,
    Trading = 1,
    AvailableForSale = 2
}

public enum InvestmentStatus
{
    Active = 0,
    Matured = 1,
    Sold = 2,
    WrittenOff = 3
}