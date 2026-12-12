namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Stores the actual value of a statistical key figure for a specific period and cost center.
/// Used as the basis for cost allocations.
/// </summary>
public class StatisticalKeyFigureValue : BaseEntity
{
    public Guid StatisticalKeyFigureId { get; set; }
    public Guid CostCenterId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public decimal Value { get; set; }
    public string? Notes { get; set; }
    public virtual StatisticalKeyFigure StatisticalKeyFigure { get; set; } = null!;
    public virtual CostCenter CostCenter { get; set; } = null!;
}