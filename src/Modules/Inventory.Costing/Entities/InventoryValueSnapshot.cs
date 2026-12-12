namespace OberstoneERP.Modules.Inventory.Costing.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;


/// <summary>
/// Tracks the inventory value for an item across warehouses for a specific accounting period.
/// Provides the basis for inventory valuation reports and GL reconciliation.
/// </summary>
public class InventoryValueSnapshot : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Fiscal period this snapshot belongs to.</summary>
    public Guid FiscalPeriodId { get; set; }

    /// <summary>Snapshot date.</summary>
    public DateTime SnapshotDate { get; set; }

    /// <summary>Quantity on hand at snapshot time.</summary>
    public decimal QuantityOnHand { get; set; }

    /// <summary>Unit cost at snapshot time.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Total inventory value.</summary>
    public decimal TotalValue { get; set; }

    /// <summary>Costing method used.</summary>
    public CostingMethod CostingMethod { get; set; }

    /// <summary>Indicates if this snapshot is the period-closing snapshot.</summary>
    public bool IsPeriodClosing { get; set; }



}
