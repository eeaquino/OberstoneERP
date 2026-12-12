namespace OberstoneERP.Modules.Sales.Quotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

/// <summary>
/// Represents a sales quote header. A sales quote is a formal offer to a customer
/// specifying products, quantities, prices, and terms.
/// </summary>
public class SalesQuote : BaseEntity
{
    /// <summary>
    /// Company this quote belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Site associated with this quote.
    /// </summary>
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Customer receiving the quote.
    /// </summary>
    public Guid CustomerId { get; set; }

    /// <summary>
    /// Customer contact for this quote.
    /// </summary>
    public Guid? CustomerContactId { get; set; }

    /// <summary>
    /// Unique quote number.
    /// </summary>
    public string QuoteNumber { get; set; } = string.Empty;

    /// <summary>
    /// Status of the quote.
    /// </summary>
    public SalesQuoteStatus Status { get; set; } = SalesQuoteStatus.Draft;

    /// <summary>
    /// Date the quote was created.
    /// </summary>
    public DateTime? QuoteDate { get; set; }

    /// <summary>
    /// Date quote expires.
    /// </summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>
    /// Date quote was sent to customer.
    /// </summary>
    public DateTime? SentDate { get; set; }

    /// <summary>
    /// Date quote was accepted.
    /// </summary>
    public DateTime? AcceptedDate { get; set; }

    /// <summary>
    /// Date quote was rejected.
    /// </summary>
    public DateTime? RejectedDate { get; set; }

    /// <summary>
    /// Sales representative.
    /// </summary>
    public Guid? SalesRepId { get; set; }

    /// <summary>
    /// Customer's RFQ / reference number.
    /// </summary>
    public string? CustomerReference { get; set; }

    /// <summary>
    /// Ship-to address (may differ from customer default).
    /// </summary>
    public string? ShipToAddressLine1 { get; set; }
    public string? ShipToAddressLine2 { get; set; }
    public string? ShipToCity { get; set; }
    public string? ShipToStateProvince { get; set; }
    public string? ShipToPostalCode { get; set; }
    public string? ShipToCountryCode { get; set; }

    /// <summary>
    /// Bill-to address.
    /// </summary>
    public string? BillToAddressLine1 { get; set; }
    public string? BillToAddressLine2 { get; set; }
    public string? BillToCity { get; set; }
    public string? BillToStateProvince { get; set; }
    public string? BillToPostalCode { get; set; }
    public string? BillToCountryCode { get; set; }

    /// <summary>
    /// Currency for this quote.
    /// </summary>
    public Guid CurrencyId { get; set; }

    /// <summary>
    /// Exchange rate to base currency.
    /// </summary>
    public decimal ExchangeRate { get; set; } = 1m;

    /// <summary>
    /// Payment terms.
    /// </summary>
    public Guid? PaymentTermsId { get; set; }

    /// <summary>
    /// Shipping method.
    /// </summary>
    public Guid? ShippingMethodId { get; set; }

    /// <summary>
    /// Freight terms (e.g., FOB Origin, FOB Destination).
    /// </summary>
    public string? FreightTerms { get; set; }

    /// <summary>
    /// Subtotal before discounts and tax.
    /// </summary>
    public decimal Subtotal { get; set; }

    /// <summary>
    /// Discount percentage applied to the quote.
    /// </summary>
    public decimal DiscountPercent { get; set; }

    /// <summary>
    /// Discount amount.
    /// </summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>
    /// Tax amount.
    /// </summary>
    public decimal TaxAmount { get; set; }

    /// <summary>
    /// Freight / shipping charges.
    /// </summary>
    public decimal FreightAmount { get; set; }

    /// <summary>
    /// Miscellaneous charges.
    /// </summary>
    public decimal MiscellaneousAmount { get; set; }

    /// <summary>
    /// Total quote amount.
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Rejection reason.
    /// </summary>
    public string? RejectionReason { get; set; }

    /// <summary>
    /// Sales order created from this quote.
    /// </summary>
    public Guid? ConvertedToOrderId { get; set; }

    /// <summary>
    /// Notes printed on the quote.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Internal notes not visible to customer.
    /// </summary>
    public string? InternalNotes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Finance.AccountsReceivable.Entities.Customer Customer { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual PaymentTerms? PaymentTerms { get; set; }
    public virtual ICollection<SalesQuoteLine> Lines { get; set; } = [];
}
