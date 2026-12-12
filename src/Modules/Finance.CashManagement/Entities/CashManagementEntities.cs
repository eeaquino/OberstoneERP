namespace OberstoneERP.Modules.Finance.CashManagement.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class BankAccount : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? TreasuryAccountId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? BankName { get; set; }
    public string? BranchCode { get; set; }
    public string? IBAN { get; set; }
    public string? SWIFT { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal CurrentBalance { get; set; }
    public decimal AvailableBalance { get; set; }
    public DateTime? LastReconciliationDate { get; set; }
    public decimal? LastReconciliationBalance { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual ICollection<BankTransaction> Transactions { get; set; } = [];
    public virtual ICollection<BankReconciliation> Reconciliations { get; set; } = [];
}

public class BankTransaction : BaseEntity
{
    public Guid BankAccountId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime TransactionDate { get; set; }
    public DateTime ValueDate { get; set; }
    public string? Reference { get; set; }
    public string? Description { get; set; }
    public decimal Amount { get; set; }
    public BankTransactionType TransactionType { get; set; }
    public bool IsReconciled { get; set; }
    public Guid? ReconciliationId { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual BankReconciliation? Reconciliation { get; set; }
}

public class BankReconciliation : BaseEntity
{
    public Guid BankAccountId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime ReconciliationDate { get; set; }
    public decimal StatementBalance { get; set; }
    public decimal BookBalance { get; set; }
    public decimal Difference { get; set; }
    public ReconciliationStatus Status { get; set; } = ReconciliationStatus.InProgress;
    public DateTime? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual ICollection<BankTransaction> Transactions { get; set; } = [];
}

public class CashForecast : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime ForecastDate { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal ProjectedInflow { get; set; }
    public decimal ProjectedOutflow { get; set; }
    public decimal NetCashFlow { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal ClosingBalance { get; set; }
    public ForecastPeriodType PeriodType { get; set; } = ForecastPeriodType.Monthly;
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}

public enum BankTransactionType
{
    Deposit = 0,
    Withdrawal = 1,
    Transfer = 2,
    Fee = 3,
    Interest = 4,
    Adjustment = 5
}

public enum ReconciliationStatus
{
    InProgress = 0,
    Completed = 1,
    Confirmed = 2
}

public enum ForecastPeriodType
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2,
    Quarterly = 3
}
