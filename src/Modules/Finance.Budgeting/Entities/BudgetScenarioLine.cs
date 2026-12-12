namespace OberstoneERP.Modules.Finance.Budgeting.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a line item within a budget scenario.
/// </summary>
public class BudgetScenarioLine : BaseEntity
{
    public Guid BudgetScenarioId { get; set; }
    public Guid AccountId { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? ProfitCenterId { get; set; }
    public decimal OriginalAmount { get; set; }
    public decimal AdjustedAmount { get; set; }
    public decimal Variance => AdjustedAmount - OriginalAmount;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual BudgetScenario BudgetScenario { get; set; } = null!;
    public virtual Account Account { get; set; } = null!;
}
