namespace OberstoneERP.Modules.Sales.Orders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

/// <summary>
/// Represents a sales order header. A sales order is a confirmed customer order
/// to deliver products or services at specified quantities, prices, and dates.
/// Upon shipment, it drives the accounts receivable invoice.
/// </summary>
public class SalesOrder : BaseEntity
{
    /// <summary>
    /// Company this order belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Site fulfilling this order.
    /// </summary>
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Customer placing the order.
    /// </summary>
    public Guid CustomerId { get; set; }

    /// <summary>
    /// Customer contact for this order.
    /// </summary>
    public Guid? CustomerContactId { get; set; }

    /// <summary>
    /// Unique sales order number.
    /// </summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>
    /// Type of sales order.
    /// </summary>
    public SalesOrderType OrderType { get; set; } = SalesOrderType.Standard;

    /// <summary>
    /// Status of the order.
    /// </summary>
    public SalesOrderStatus Status { get; set; } = SalesOrderStatus.Draft;

    /// <summary>
    /// Date the order was placed.
    /// </summary>
    public DateTime? OrderDate { get; set; }

    /// <summary>
    /// Requested delivery / ship date.
    /// </summary>
    public DateTime? RequestedDeliveryDate { get; set; }

    /// <summary>
    /// Promised / scheduled ship date.
    /// </summary>
    public DateTime? ScheduledShipDate { get; set; }

    /// <summary>
    /// Actual ship date.
    /// </summary>
    public DateTime? ActualShipDate { get; set; }

    /// <summary>
    /// Date the order was closed.
    /// </summary>
    public DateTime? ClosedDate { get; set; }

    /// <summary>
    /// Sales representative.
    /// </summary>
    public Guid? SalesRepId { get; set; }

    /// <summary>
    /// Customer's purchase order number.
    /// </summary>
    public string? CustomerPurchaseOrder { get; set; }

    /// <summary>
    /// Source quote if converted from a quote.
    /// </summary>
    public Guid? SourceQuoteId { get; set; }

    /// <summary>
    /// Ship-to address.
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
    /// Currency for this order.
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
    /// Carrier / shipping company.
    /// </summary>
    public string? Carrier { get; set; }

    /// <summary>
    /// Tracking number.
    /// </summary>
    public string? TrackingNumber { get; set; }

    /// <summary>
    /// Subtotal before discounts and tax.
    /// </summary>
    public decimal Subtotal { get; set; }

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
    /// Total order amount.
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Total amount shipped to date.
    /// </summary>
    public decimal ShippedAmount { get; set; }

    /// <summary>
    /// Total amount invoiced to date.
    /// </summary>
    public decimal InvoicedAmount { get; set; }

    /// <summary>
    /// Whether the order requires credit check before release.
    /// </summary>
    public bool RequiresCreditCheck { get; set; } = true;

    /// <summary>
    /// Whether credit has been approved.
    /// </summary>
    public bool IsCreditApproved { get; set; }

    /// <summary>
    /// Credit approval date.
    /// </summary>
    public DateTime? CreditApprovedDate { get; set; }

    /// <summary>
    /// Credit approved by user ID.
    /// </summary>
    public Guid? CreditApprovedBy { get; set; }

    /// <summary>
    /// Whether partial shipments are allowed.
    /// </summary>
    public bool AllowPartialShipment { get; set; } = true;

    /// <summary>
    /// Whether the order requires customer confirmation.
    /// </summary>
    public bool RequiresConfirmation { get; set; }

    /// <summary>
    /// Whether customer has confirmed the order.
    /// </summary>
    public bool IsConfirmed { get; set; }

    /// <summary>
    /// Confirmation date.
    /// </summary>
    public DateTime? ConfirmedDate { get; set; }

    /// <summary>
    /// Notes printed on the order.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Internal notes not visible to customer.
    /// </summary>
    public string? InternalNotes { get; set; }

    /// <summary>
    /// Cancellation reason.
    /// </summary>
    public string? CancellationReason { get; set; }

    /// <summary>
    /// Hold reason.
    /// </summary>
    public string? HoldReason { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Finance.AccountsReceivable.Entities.Customer Customer { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual PaymentTerms? PaymentTerms { get; set; }
    public virtual ICollection<SalesOrderLine> Lines { get; set; } = [];
    public virtual ICollection<SalesShipment> Shipments { get; set; } = [];
}
