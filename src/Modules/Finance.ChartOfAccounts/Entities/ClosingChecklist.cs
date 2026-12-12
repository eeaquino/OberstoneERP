namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a reusable closing checklist template for period-end or year-end financial close.
/// Contains an ordered set of tasks that must be completed.
/// </summary>
public class ClosingChecklist : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ClosingChecklistType ChecklistType { get; set; } = ClosingChecklistType.MonthEnd;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ClosingTask> Tasks { get; set; } = [];
    public virtual ICollection<ClosingChecklistInstance> Instances { get; set; } = [];
}

public enum ClosingChecklistType
{
    MonthEnd = 0,
    QuarterEnd = 1,
    YearEnd = 2,
    Daily = 3
}