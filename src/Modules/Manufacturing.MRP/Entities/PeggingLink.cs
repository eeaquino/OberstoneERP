namespace OberstoneERP.Modules.Manufacturing.MRP.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Pegging link — traces a supply (planned order, purchase order, work order)
/// to its specific demand source (sales order, forecast, higher-level work order).
/// </summary>
public class PeggingLink : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>
    /// The item being pegged.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// The MRP plan this pegging belongs to.
    /// </summary>
    public Guid MRPPlanId { get; set; }

    /// <summary>
    /// Type of supply: PlannedOrder, WorkOrder, PurchaseOrder, TransferOrder.
    /// </summary>
    public string SupplyType { get; set; } = string.Empty;

    /// <summary>
    /// ID of the supply document/record.
    /// </summary>
    public Guid SupplyId { get; set; }

    /// <summary>
    /// Supply quantity available for pegging.
    /// </summary>
    public decimal SupplyQuantity { get; set; }

    /// <summary>
    /// Supply date.
    /// </summary>
    public DateOnly SupplyDate { get; set; }

    /// <summary>
    /// Type of demand: SalesOrder, Forecast, WorkOrderComponent, SafetyStock.
    /// </summary>
    public string DemandType { get; set; } = string.Empty;

    /// <summary>
    /// ID of the demand document/record.
    /// </summary>
    public Guid DemandId { get; set; }

    /// <summary>
    /// Demand quantity covered by this peg.
    /// </summary>
    public decimal PeggedQuantity { get; set; }

    /// <summary>
    /// Demand date.
    /// </summary>
    public DateOnly DemandDate { get; set; }

    /// <summary>
    /// Pegging level (0 = top-level demand, 1+ = derived).
    /// </summary>
    public int PeggingLevel { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual MRPPlan MRPPlan { get; set; } = null!;
}
