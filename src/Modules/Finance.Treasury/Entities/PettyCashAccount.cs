namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a petty cash account for managing small cash-on-hand funds.
/// </summary>
public class PettyCashAccount : BaseEntity
{
    /// <summary>
    /// Company this petty cash account belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Site where the petty cash is held.
    /// </summary>
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique code for the petty cash account.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Name/description of the petty cash fund.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Custodian responsible for the fund.
    /// </summary>
    public string? Custodian { get; set; }

    /// <summary>
    /// Currency ID.
    /// </summary>
    public Guid CurrencyId { get; set; }

    /// <summary>
    /// General ledger account ID for this petty cash.
    /// </summary>
    public Guid GLAccountId { get; set; }

    /// <summary>
    /// Imprest (base) amount for the fund.
    /// </summary>
    public decimal ImprestAmount { get; set; }

    /// <summary>
    /// Current available balance.
    /// </summary>
    public decimal CurrentBalance { get; set; }

    /// <summary>
    /// Minimum balance before replenishment is required.
    /// </summary>
    public decimal? MinimumBalance { get; set; }

    /// <summary>
    /// Indicates whether the account is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Notes about the petty cash account.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Currency Currency { get; set; } = null!;
    public virtual Account GLAccount { get; set; } = null!;
    public virtual ICollection<PettyCashTransaction> Transactions { get; set; } = [];
}