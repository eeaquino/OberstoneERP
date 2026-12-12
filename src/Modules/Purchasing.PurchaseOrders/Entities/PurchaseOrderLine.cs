namespace OberstoneERP.Modules.Purchasing.PurchaseOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on a purchase order.
/// </summary>
public class PurchaseOrderLine : BaseEntity
{
    /// <summary>Parent purchase order.</summary>
    public Guid PurchaseOrderId { get; set; }

    /// <summary>Line number for ordering.</summary>
    public int LineNumber { get; set; }

    /// <summary>Company.</summary>
    public Guid CompanyId { get; set; }

    /// <summary>Item being ordered (optional for non-stock items).</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Item code / part number at time of order.</summary>
    public string? ItemCode { get; set; }

    /// <summary>Vendor's item number.</summary>
    public string? VendorItemNumber { get; set; }

    /// <summary>Description of the item or service.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>GL account for non-stock purchases.</summary>
    public Guid? AccountId { get; set; }

    /// <summary>Quantity ordered.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Unit of measure.</summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>Unit price in order currency.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Discount percent for this line.</summary>
    public decimal DiscountPercent { get; set; }

    /// <summary>Discount amount for this line.</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Net amount (Quantity * UnitPrice - Discount).</summary>
    public decimal NetAmount { get; set; }

    /// <summary>Tax amount for this line.</summary>
    public decimal TaxAmount { get; set; }

    /// <summary>Tax code applied.</summary>
    public Guid? TaxCodeId { get; set; }

    /// <summary>Total line amount.</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>Requested delivery date for this line.</summary>
    public DateTime? RequestedDeliveryDate { get; set; }

    /// <summary>Promised delivery date from vendor.</summary>
    public DateTime? PromisedDeliveryDate { get; set; }

    /// <summary>Quantity already received.</summary>
    public decimal ReceivedQuantity { get; set; }

    /// <summary>Quantity already invoiced.</summary>
    public decimal InvoicedQuantity { get; set; }

    /// <summary>Quantity already returned.</summary>
    public decimal ReturnedQuantity { get; set; }

    /// <summary>Whether this line is closed (fully received/invoiced).</summary>
    public bool IsClosed { get; set; }

    /// <summary>Status notes for this line.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual PurchaseOrder PurchaseOrder { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
