namespace OberstoneERP.Modules.Finance.Intercompany.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Records an execution of the financial consolidation process.
/// Tracks which consolidation group and period was processed.
/// </summary>
public class ConsolidationRun : BaseEntity
{
    public Guid ConsolidationGroupId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public string RunNumber { get; set; } = string.Empty;
    public DateTime RunDate { get; set; }
    public int CompaniesConsolidated { get; set; }
    public int EliminationEntriesCreated { get; set; }
    public int AdjustmentEntriesCreated { get; set; }
    public ConsolidationRunStatus Status { get; set; } = ConsolidationRunStatus.Draft;
    public DateTime? CompletedAt { get; set; }
    public Guid? ExecutedBy { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ConsolidationGroup ConsolidationGroup { get; set; } = null!;
    public virtual FiscalPeriod FiscalPeriod { get; set; } = null!;
    public virtual ICollection<ConsolidationEntry> Entries { get; set; } = [];
}

public enum ConsolidationRunStatus
{
    Draft = 0,
    InProgress = 1,
    Completed = 2,
    CompletedWithErrors = 3,
    Failed = 4
}