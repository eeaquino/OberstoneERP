namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a batch run that generates customer statements.
/// Tracks the execution of a statement generation cycle.
/// </summary>
public class StatementRun : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RunNumber { get; set; } = string.Empty;
    public DateTime RunDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public int TotalCustomers { get; set; }
    public int StatementsGenerated { get; set; }
    public int StatementsSent { get; set; }
    public int StatementsFailed { get; set; }
    public StatementRunStatus Status { get; set; } = StatementRunStatus.Completed;
    public Guid? ExecutedBy { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<CustomerStatement> Statements { get; set; } = [];
}

public enum StatementRunStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    CompletedWithErrors = 3,
    Failed = 4
}