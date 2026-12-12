namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Records the execution of a cost allocation rule or cycle.
/// Captures the results and journal entries generated during allocation.
/// </summary>
public class CostAllocationRun : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? CostAllocationRuleId { get; set; }
    public Guid? AllocationCycleId { get; set; }
    public string RunNumber { get; set; } = string.Empty;
    public DateTime RunDate { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public decimal TotalAllocatedAmount { get; set; }
    public int TargetCount { get; set; }
    public CostAllocationRunStatus Status { get; set; } = CostAllocationRunStatus.Completed;
    public Guid? JournalEntryId { get; set; }
    public Guid? ExecutedBy { get; set; }
    public DateTime? ExecutedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Notes { get; set; }
    public virtual CostAllocationRule? CostAllocationRule { get; set; }
    public virtual AllocationCycle? AllocationCycle { get; set; }
}

public enum CostAllocationRunStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Failed = 3,
    Reversed = 4
}