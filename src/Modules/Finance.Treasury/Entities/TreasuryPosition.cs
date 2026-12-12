namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a daily snapshot of cash positions across bank accounts.
/// Used for cash positioning and liquidity management.
/// </summary>
public class TreasuryPosition : BaseEntity
{
    /// <summary>
    /// Company this position belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Bank account this position is for.
    /// </summary>
    public Guid BankAccountId { get; set; }

    /// <summary>
    /// Position date.
    /// </summary>
    public DateTime PositionDate { get; set; }

    /// <summary>
    /// Currency ID.
    /// </summary>
    public Guid CurrencyId { get; set; }

    /// <summary>
    /// Opening balance at start of day.
    /// </summary>
    public decimal OpeningBalance { get; set; }

    /// <summary>
    /// Closing balance at end of day.
    /// </summary>
    public decimal ClosingBalance { get; set; }

    /// <summary>
    /// Total inflows during the day.
    /// </summary>
    public decimal TotalInflows { get; set; }

    /// <summary>
    /// Total outflows during the day.
    /// </summary>
    public decimal TotalOutflows { get; set; }

    /// <summary>
    /// Net cash flow for the day.
    /// </summary>
    public decimal NetCashFlow => TotalInflows - TotalOutflows;

    /// <summary>
    /// Available balance (considering pending items).
    /// </summary>
    public decimal AvailableBalance { get; set; }

    /// <summary>
    /// Notes about the position.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}