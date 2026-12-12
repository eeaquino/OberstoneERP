namespace OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Material component requirement for a work order, derived from the BOM.
/// Tracks planned vs actual material consumption.
/// </summary>
public class WorkOrderComponent : BaseEntity
{
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// The BOM component line this is derived from.
    /// </summary>
    public Guid? BOMComponentId { get; set; }

    /// <summary>
    /// The component item required (FK to Inventory.Items).
    /// </summary>
    public Guid ComponentItemId { get; set; }

    /// <summary>
    /// Line number matching the BOM.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Quantity required per the BOM (adjusted for order quantity and scrap).
    /// </summary>
    public decimal RequiredQuantity { get; set; }

    /// <summary>
    /// Quantity issued/consumed so far.
    /// </summary>
    public decimal IssuedQuantity { get; set; }

    /// <summary>
    /// Quantity remaining to issue.
    /// </summary>
    public decimal RemainingQuantity { get; set; }

    /// <summary>
    /// Unit of measure.
    /// </summary>
    public string Uom { get; set; } = "EA";

    /// <summary>
    /// The operation sequence where this material is needed.
    /// </summary>
    public int? RequiredAtOperationSequence { get; set; }

    /// <summary>
    /// Whether this component is backflushed.
    /// </summary>
    public bool IsBackflush { get; set; }

    /// <summary>
    /// Status of material fulfillment.
    /// </summary>
    public ComponentFulfillmentStatus FulfillmentStatus { get; set; } = ComponentFulfillmentStatus.NotIssued;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual WorkOrder WorkOrder { get; set; } = null!;
}

public enum ComponentFulfillmentStatus
{
    NotIssued = 0,
    PartiallyIssued = 1,
    FullyIssued = 2,
    OverIssued = 3
}
