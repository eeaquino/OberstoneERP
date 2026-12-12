namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a task within a closing checklist template. Each task represents
/// a required action during the financial close process with dependencies and sequencing.
/// </summary>
public class ClosingTask : BaseEntity
{
    public Guid ClosingChecklistId { get; set; }
    public Guid? ClosingChecklistInstanceId { get; set; }
    public Guid? ParentTaskId { get; set; }
    public int Sequence { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ResponsibleRole { get; set; }
    public Guid? AssignedTo { get; set; }
    public int EstimatedMinutes { get; set; }
    public ClosingTaskStatus Status { get; set; } = ClosingTaskStatus.Pending;
    public DateTime? DueDate { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
    public string? CompletionNotes { get; set; }
    public bool IsBlocking { get; set; }
    public string? DependencyExpression { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ClosingChecklist ClosingChecklist { get; set; } = null!;
    public virtual ClosingChecklistInstance? ClosingChecklistInstance { get; set; }
    public virtual ClosingTask? ParentTask { get; set; }
    public virtual ICollection<ClosingTask> ChildTasks { get; set; } = [];
}

public enum ClosingTaskStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Skipped = 3,
    Overdue = 4
}