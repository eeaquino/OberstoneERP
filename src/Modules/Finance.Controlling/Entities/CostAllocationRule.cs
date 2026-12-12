namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a rule for allocating costs from source cost centers to target cost centers
/// or other controlling objects. Supports allocation cycles for period-end processing.
/// </summary>
public class CostAllocationRule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? AllocationCycleId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AllocationMethod AllocationMethod { get; set; }
    public Guid SourceCostCenterId { get; set; }
    public Guid SourceCostElementId { get; set; }
    public Guid? StatisticalKeyFigureId { get; set; }
    public decimal FixedPercentage { get; set; }
    public bool IsRecurring { get; set; }
    public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Monthly;
    public int Sequence { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string? Notes { get; set; }
    public virtual AllocationCycle? AllocationCycle { get; set; }
    public virtual CostCenter SourceCostCenter { get; set; } = null!;
    public virtual CostElement SourceCostElement { get; set; } = null!;
    public virtual StatisticalKeyFigure? StatisticalKeyFigure { get; set; }
    public virtual ICollection<CostAllocationTarget> Targets { get; set; } = [];
    public virtual ICollection<CostAllocationRun> Runs { get; set; } = [];
}

public enum AllocationMethod
{
    FixedPercentage = 0,
    StatisticalKeyFigure = 1,
    EvenDistribution = 2,
    ByAmount = 3,
    ByQuantity = 4
}

public enum RecurrenceFrequency
{
    Monthly = 0,
    Quarterly = 1,
    Annually = 2
}