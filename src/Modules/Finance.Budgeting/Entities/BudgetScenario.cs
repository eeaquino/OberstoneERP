namespace OberstoneERP.Modules.Finance.Budgeting.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a what-if budget scenario for planning and analysis.
/// Separate from BudgetVersion which tracks time-based iterations.
/// </summary>
public class BudgetScenario : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public BudgetScenarioType ScenarioType { get; set; }
    public Guid? BaseBudgetVersionId { get; set; }
    public decimal AdjustmentPercent { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BudgetVersion? BaseBudgetVersion { get; set; }
    public virtual ICollection<BudgetScenarioLine> Lines { get; set; } = [];
}

public enum BudgetScenarioType
{
    BestCase = 0,
    WorstCase = 1,
    MostLikely = 2,
    Custom = 3,
    Growth = 4,
    Downsizing = 5
}