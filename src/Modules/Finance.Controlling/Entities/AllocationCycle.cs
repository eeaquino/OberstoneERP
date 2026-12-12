namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an allocation cycle that groups multiple cost allocation rules
/// to be executed in a specific sequence during period-end closing.
/// </summary>
public class AllocationCycle : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AllocationCycleStatus Status { get; set; } = AllocationCycleStatus.Active;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public virtual ICollection<CostAllocationRule> Rules { get; set; } = [];
    public virtual ICollection<CostAllocationRun> Runs { get; set; } = [];
}

public enum AllocationCycleStatus
{
    Draft = 0,
    Active = 1,
    Inactive = 2,
    Archived = 3
}