namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a loan or borrowing arrangement.
/// Tracks principal, terms, interest calculation, and amortization.
/// </summary>
public class Loan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string LoanNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public LoanType LoanType { get; set; }
    public string? LenderName { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal OriginalPrincipal { get; set; }
    public decimal CurrentPrincipal { get; set; }
    public decimal InterestRate { get; set; }
    public InterestCalculationMethod InterestMethod { get; set; } = InterestCalculationMethod.Simple;
    public DateTime StartDate { get; set; }
    public DateTime? MaturityDate { get; set; }
    public int? TotalInstallments { get; set; }
    public int? InstallmentsPaid { get; set; }
    public decimal InstallmentAmount { get; set; }
    public PaymentFrequency PaymentFrequency { get; set; } = PaymentFrequency.Monthly;
    public Guid LoanPayableAccountId { get; set; }
    public Guid? InterestExpenseAccountId { get; set; }
    public Guid? EscrowAccountId { get; set; }
    public string? CollateralDescription { get; set; }
    public LoanStatus Status { get; set; } = LoanStatus.Active;
    public bool IsCovenantRequired { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual Account LoanPayableAccount { get; set; } = null!;
    public virtual Account? InterestExpenseAccount { get; set; }
    public virtual Account? EscrowAccount { get; set; }
    public virtual ICollection<LoanScheduleLine> Schedule { get; set; } = [];
    public virtual ICollection<LoanTransaction> Transactions { get; set; } = [];
    public virtual ICollection<LoanCovenant> Covenants { get; set; } = [];
}

public enum LoanType
{
    TermLoan = 0,
    RevolvingCredit = 1,
    Mortgage = 2,
    Bond = 3,
    PromissoryNote = 4,
    IntercompanyLoan = 5,
    EquipmentFinancing = 6,
    Other = 99
}

public enum InterestCalculationMethod
{
    Simple = 0,
    Amortized = 1,
    Compound = 2,
    StraightLine = 3
}

public enum LoanStatus
{
    Application = 0,
    Approved = 1,
    Active = 2,
    InDefault = 3,
    PaidOff = 4,
    Restructured = 5,
    WrittenOff = 6
}