namespace OberstoneERP.Modules.Sales.Orders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on a sales order.
/// </summary>
public class SalesOrderLine : BaseEntity
{
    /// <summary>
    /// Parent sales order.
    /// </summary>
    public Guid SalesOrderId { get; set; }

    /// <summary>
    /// Line number for ordering.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Company.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Item being ordered (optional for service/free-text lines).
    /// </summary>
    public Guid? ItemId { get; set; }

    /// <summary>
    /// Item code at time of order.
    /// </summary>
    public string? ItemCode { get; set; }

    /// <summary>
    /// Customer's item number.
    /// </summary>
    public string? CustomerItemNumber { get; set; }

    /// <summary>
    /// Description of the item or service.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Quantity ordered.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Unit of measure.
    /// </summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>
    /// Unit price in order currency.
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Discount percent for this line.
    /// </summary>
    public decimal DiscountPercent { get; set; }

    /// <summary>
    /// Discount amount for this line.
    /// </summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>
    /// Net amount (Quantity * UnitPrice - Discount).
    /// </summary>
    public decimal NetAmount { get; set; }

    /// <summary>
    /// Tax amount for this line.
    /// </summary>
    public decimal TaxAmount { get; set; }

    /// <summary>
    /// Tax code applied.
    /// </summary>
    public Guid? TaxCodeId { get; set; }

    /// <summary>
    /// Total line amount.
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Quantity already shipped.
    /// </summary>
    public decimal ShippedQuantity { get; set; }

    /// <summary>
    /// Quantity already invoiced.
    /// </summary>
    public decimal InvoicedQuantity { get; set; }

    /// <summary>
    /// Quantity already returned.
    /// </summary>
    public decimal ReturnedQuantity { get; set; }

    /// <summary>
    /// Quantity on backorder.
    /// </summary>
    public decimal BackorderedQuantity { get; set; }

    /// <summary>
    /// Requested delivery date for this line.
    /// </summary>
    public DateTime? RequestedDeliveryDate { get; set; }

    /// <summary>
    /// Scheduled ship date for this line.
    /// </summary>
    public DateTime? ScheduledShipDate { get; set; }

    /// <summary>
    /// Actual ship date for this line.
    /// </summary>
    public DateTime? ActualShipDate { get; set; }

    /// <summary>
    /// Warehouse for fulfillment.
    /// </summary>
    public Guid? WarehouseId { get; set; }

    /// <summary>
    /// Whether this line is closed (fully shipped/invoiced).
    /// </summary>
    public bool IsClosed { get; set; }

    /// <summary>
    /// Notes for this line.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual SalesOrder SalesOrder { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Inventory.Items.Entities.Item? Item { get; set; }
}
