namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a cash pooling arrangement where multiple bank account balances
/// are concentrated or swept into a master account for liquidity optimization.
/// </summary>
public class CashPooling : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid MasterBankAccountId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CashPoolingType PoolingType { get; set; } = CashPoolingType.Notional;
    public decimal? MinimumBalance { get; set; }
    public decimal? TargetBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount MasterBankAccount { get; set; } = null!;
    public virtual ICollection<CashPoolingAccount> ParticipantAccounts { get; set; } = [];
}

public enum CashPoolingType
{
    Notional = 0,
    Physical = 1,
    ZeroBalancing = 2,
    TargetBalancing = 3
}