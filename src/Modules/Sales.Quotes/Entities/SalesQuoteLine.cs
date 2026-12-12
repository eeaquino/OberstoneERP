namespace OberstoneERP.Modules.Sales.Quotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on a sales quote.
/// </summary>
public class SalesQuoteLine : BaseEntity
{
    /// <summary>
    /// Parent sales quote.
    /// </summary>
    public Guid SalesQuoteId { get; set; }

    /// <summary>
    /// Line number for ordering.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Company.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Item being quoted (optional for service/free-text lines).
    /// </summary>
    public Guid? ItemId { get; set; }

    /// <summary>
    /// Item code at time of quote.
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
    /// Quantity quoted.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Unit of measure.
    /// </summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>
    /// Unit price in quote currency.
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
    /// Estimated delivery date.
    /// </summary>
    public DateTime? EstimatedDeliveryDate { get; set; }

    /// <summary>
    /// Notes for this line.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual SalesQuote SalesQuote { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Inventory.Items.Entities.Item? Item { get; set; }
}
