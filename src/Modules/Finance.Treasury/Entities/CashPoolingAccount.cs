namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Links a participating bank account to a cash pooling arrangement.
/// </summary>
public class CashPoolingAccount : BaseEntity
{
    public Guid CashPoolingId { get; set; }
    public Guid BankAccountId { get; set; }
    public int Priority { get; set; }
    public decimal? MinimumBalance { get; set; }
    public decimal? MaximumBalance { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual CashPooling CashPooling { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
}