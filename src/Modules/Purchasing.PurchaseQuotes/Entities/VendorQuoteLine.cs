namespace OberstoneERP.Modules.Purchasing.PurchaseQuotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on a vendor quote, responding to an RFQ line.
/// </summary>
public class VendorQuoteLine : BaseEntity
{
    public Guid VendorQuoteId { get; set; }
    public Guid? RfqLineId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Line number.</summary>
    public int LineNumber { get; set; }

    /// <summary>Item code (vendor's part number).</summary>
    public string? ItemCode { get; set; }

    /// <summary>Our item ID.</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Quantity quoted.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Unit of measure.</summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>Unit price.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Discount percent.</summary>
    public decimal DiscountPercent { get; set; }

    /// <summary>Net amount.</summary>
    public decimal NetAmount { get; set; }

    /// <summary>Tax amount.</summary>
    public decimal TaxAmount { get; set; }

    /// <summary>Total line amount.</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>Promised delivery date.</summary>
    public DateTime? DeliveryDate { get; set; }

    /// <summary>Lead time in days for this line.</summary>
    public int? LeadTimeDays { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual VendorQuote VendorQuote { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
