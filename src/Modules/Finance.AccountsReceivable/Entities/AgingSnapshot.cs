namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Stores a point-in-time snapshot of accounts receivable aging.
/// Used for reporting and trend analysis without recalculating from transactions.
/// </summary>
public class AgingSnapshot : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public DateTime SnapshotDate { get; set; }
    public decimal CurrentBalance { get; set; }
    public decimal Amount1to30Days { get; set; }
    public decimal Amount31to60Days { get; set; }
    public decimal Amount61to90Days { get; set; }
    public decimal AmountOver90Days { get; set; }
    public decimal AmountOver180Days { get; set; }
    public decimal AmountOver365Days { get; set; }
    public decimal TotalOutstanding { get; set; }
    public decimal? AllowanceForDoubtfulAccounts { get; set; }
    public Guid CurrencyId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Customer Customer { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}