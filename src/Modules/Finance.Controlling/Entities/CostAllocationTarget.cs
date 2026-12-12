namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a target destination for a cost allocation rule.
/// Specifies which cost center receives the allocated costs and at what proportion.
/// </summary>
public class CostAllocationTarget : BaseEntity
{
    public Guid CostAllocationRuleId { get; set; }
    public Guid TargetCostCenterId { get; set; }
    public decimal AllocationPercentage { get; set; }
    public decimal? FixedAmount { get; set; }
    public string? Notes { get; set; }
    public virtual CostAllocationRule CostAllocationRule { get; set; } = null!;
    public virtual CostCenter TargetCostCenter { get; set; } = null!;
}