namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a statistical key figure used as an allocation driver.
/// Examples: headcount, square footage, machine hours, units produced, revenue.
/// </summary>
public class StatisticalKeyFigure : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public StatisticalKeyFigureCategory Category { get; set; }
    public string? UnitOfMeasure { get; set; }
    public int DecimalPlaces { get; set; } = 2;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public virtual ICollection<StatisticalKeyFigureValue> Values { get; set; } = [];
    public virtual ICollection<CostAllocationRule> AllocationRules { get; set; } = [];
}

public enum StatisticalKeyFigureCategory
{
    Personnel = 0,
    Space = 1,
    Equipment = 2,
    Activity = 3,
    Financial = 4,
    Other = 99
}