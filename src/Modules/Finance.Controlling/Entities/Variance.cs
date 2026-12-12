namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Stores structured variance analysis results comparing actual costs
/// against standard or planned costs.
/// </summary>
public class Variance : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? ItemCostId { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public VarianceType VarianceType { get; set; }
    public string? ItemCode { get; set; }
    public decimal ActualAmount { get; set; }
    public decimal StandardAmount { get; set; }
    public decimal VarianceAmount { get; set; }
    public decimal VariancePercent { get; set; }
    public VarianceDirection Direction { get; set; }
    public VarianceCategory Category { get; set; }
    public string? RootCause { get; set; }
    public string? Notes { get; set; }
    public virtual ItemCost? ItemCost { get; set; }
    public virtual CostCenter? CostCenter { get; set; }
}

public enum VarianceType
{
    MaterialPriceVariance = 0,
    MaterialQuantityVariance = 1,
    LaborRateVariance = 2,
    LaborEfficiencyVariance = 3,
    OverheadSpendingVariance = 4,
    OverheadEfficiencyVariance = 5,
    OverheadVolumeVariance = 6,
    SalesPriceVariance = 7,
    SalesVolumeVariance = 8,
    PurchasePriceVariance = 9
}

public enum VarianceDirection
{
    Favorable = 0,
    Unfavorable = 1
}

public enum VarianceCategory
{
    Price = 0,
    Quantity = 1,
    Volume = 2,
    Mix = 3,
    Timing = 4
}