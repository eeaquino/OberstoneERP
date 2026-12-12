namespace OberstoneERP.Modules.Sales.Orders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on a sales shipment.
/// </summary>
public class SalesShipmentLine : BaseEntity
{
    /// <summary>
    /// Parent shipment.
    /// </summary>
    public Guid SalesShipmentId { get; set; }

    /// <summary>
    /// Company.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Reference to the order line being shipped.
    /// </summary>
    public Guid? SalesOrderLineId { get; set; }

    /// <summary>
    /// Item being shipped.
    /// </summary>
    public Guid? ItemId { get; set; }

    /// <summary>
    /// Line number.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Item code.
    /// </summary>
    public string? ItemCode { get; set; }

    /// <summary>
    /// Description.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Quantity shipped.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Unit of measure.
    /// </summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>
    /// Location / bin picked from.
    /// </summary>
    public Guid? LocationId { get; set; }

    /// <summary>
    /// Lot number if applicable.
    /// </summary>
    public string? LotNumber { get; set; }

    /// <summary>
    /// Serial numbers shipped.
    /// </summary>
    public string? SerialNumbers { get; set; }

    /// <summary>
    /// Expiry date for shelf-life items.
    /// </summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>
    /// Notes.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual SalesShipment SalesShipment { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
