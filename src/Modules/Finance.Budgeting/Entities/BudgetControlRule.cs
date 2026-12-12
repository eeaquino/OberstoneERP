namespace OberstoneERP.Modules.Finance.Budgeting.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Controlling.Entities;

/// <summary>
/// Defines budget control rules that enforce spending limits.
/// Controls whether transactions are blocked or warned when approaching/exceeding budget.
/// </summary>
public class BudgetControlRule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid BudgetVersionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public BudgetControlAction ControlAction { get; set; } = BudgetControlAction.Warn;
    public decimal TolerancePercent { get; set; }
    public decimal? AbsoluteTolerance { get; set; }
    public string? AccountRangeFrom { get; set; }
    public string? AccountRangeTo { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? ProfitCenterId { get; set; }
    public int Priority { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BudgetVersion BudgetVersion { get; set; } = null!;
    public virtual CostCenter? CostCenter { get; set; }
    public virtual ProfitCenter? ProfitCenter { get; set; }
    public virtual ICollection<BudgetReservation> Reservations { get; set; } = [];
}

public enum BudgetControlAction
{
    Warn = 0,
    Block = 1,
    RequireApproval = 2,
    LogOnly = 3
}