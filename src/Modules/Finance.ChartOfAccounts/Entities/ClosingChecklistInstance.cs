namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an instance of a closing checklist executed for a specific fiscal period.
/// Tracks progress of the period-end or year-end financial close.
/// </summary>
public class ClosingChecklistInstance : BaseEntity
{
    public Guid ClosingChecklistId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public string InstanceNumber { get; set; } = string.Empty;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? StartedBy { get; set; }
    public ClosingChecklistInstanceStatus Status { get; set; } = ClosingChecklistInstanceStatus.NotStarted;
    public int TotalTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int OverdueTasks { get; set; }
    public decimal CompletionPercent => TotalTasks > 0 ? (decimal)CompletedTasks / TotalTasks * 100 : 0;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ClosingChecklist ClosingChecklist { get; set; } = null!;
    public virtual FiscalPeriod FiscalPeriod { get; set; } = null!;
    public virtual ICollection<ClosingTask> TaskRuns { get; set; } = [];
}

public enum ClosingChecklistInstanceStatus
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,
    Cancelled = 3
}