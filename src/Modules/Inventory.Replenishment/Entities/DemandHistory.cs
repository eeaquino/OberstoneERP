namespace OberstoneERP.Modules.Inventory.Replenishment.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Records historical demand data used for forecasting and replenishment calculations.
/// Supports multiple demand categories and aggregation periods.
/// </summary>
public class DemandHistory : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Period start date.</summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>Period end date.</summary>
    public DateTime PeriodEnd { get; set; }

    /// <summary>Period type.</summary>
    public DemandPeriodType PeriodType { get; set; } = DemandPeriodType.Daily;

    /// <summary>Total demand quantity for this period.</summary>
    public decimal DemandQuantity { get; set; }

    /// <summary>Number of demand transactions.</summary>
    public int TransactionCount { get; set; }

    /// <summary>Demand category.</summary>
    public DemandCategory Category { get; set; } = DemandCategory.Actual;

    public virtual Company Company { get; set; } = null!;
    public virtual Item Item { get; set; } = null!;
}

public enum DemandPeriodType
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2,
    Quarterly = 3,
    Annually = 4
}

public enum DemandCategory
{
    Actual = 0,
    Forecast = 1,
    Budget = 2,
    Adjusted = 3
}
