namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an activity type used for activity-based costing.
/// Examples: machine hours, labor hours, IT support tickets, units produced.
/// </summary>
public class ActivityType : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string UnitOfMeasure { get; set; } = string.Empty;
    public decimal RatePerUnit { get; set; }
    public Guid CostElementId { get; set; }
    public Guid? CostCenterId { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public virtual CostElement CostElement { get; set; } = null!;
    public virtual CostCenter? CostCenter { get; set; }
}