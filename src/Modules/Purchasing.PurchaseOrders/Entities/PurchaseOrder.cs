namespace OberstoneERP.Modules.Purchasing.PurchaseOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents a purchase order header. A purchase order is a formal document issued to a vendor
/// to purchase goods or services at specified prices, quantities, and delivery dates.
/// </summary>
public class PurchaseOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>Vendor / supplier.</summary>
    public Guid VendorId { get; set; }

    /// <summary>Vendor contact for this order.</summary>
    public Guid? VendorContactId { get; set; }

    /// <summary>Unique purchase order number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>Type of purchase order.</summary>
    public PurchaseOrderType OrderType { get; set; } = PurchaseOrderType.Standard;

    /// <summary>Status of the purchase order.</summary>
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;

    /// <summary>Date the order was placed/issued.</summary>
    public DateTime? OrderDate { get; set; }

    /// <summary>Requested delivery date.</summary>
    public DateTime? RequestedDeliveryDate { get; set; }

    /// <summary>Expected/promised delivery date from vendor.</summary>
    public DateTime? PromisedDeliveryDate { get; set; }

    /// <summary>Actual received date.</summary>
    public DateTime? ReceivedDate { get; set; }

    /// <summary>Date when PO was closed.</summary>
    public DateTime? ClosedDate { get; set; }

    /// <summary>Buyer / purchasing agent.</summary>
    public Guid? BuyerId { get; set; }

    /// <summary>Department requesting the purchase.</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>Ship-to address.</summary>
    public string? ShipToAddressLine1 { get; set; }
    public string? ShipToAddressLine2 { get; set; }
    public string? ShipToCity { get; set; }
    public string? ShipToStateProvince { get; set; }
    public string? ShipToPostalCode { get; set; }
    public string? ShipToCountryCode { get; set; }

    /// <summary>Bill-to address.</summary>
    public string? BillToAddressLine1 { get; set; }
    public string? BillToAddressLine2 { get; set; }
    public string? BillToCity { get; set; }
    public string? BillToStateProvince { get; set; }
    public string? BillToPostalCode { get; set; }
    public string? BillToCountryCode { get; set; }

    /// <summary>Currency for this order.</summary>
    public Guid CurrencyId { get; set; }

    /// <summary>Exchange rate to base currency.</summary>
    public decimal ExchangeRate { get; set; } = 1m;

    /// <summary>Payment terms.</summary>
    public Guid? PaymentTermsId { get; set; }

    /// <summary>Shipping method.</summary>
    public Guid? ShippingMethodId { get; set; }

    /// <summary>Freight terms (e.g. FOB Origin, FOB Destination).</summary>
    public string? FreightTerms { get; set; }

    /// <summary>Carrier / shipping company.</summary>
    public string? Carrier { get; set; }

    /// <summary>Tracking number.</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>Vendor's reference number (sales order number).</summary>
    public string? VendorReference { get; set; }

    /// <summary>Internal reference / requisition number.</summary>
    public string? InternalReference { get; set; }

    /// <summary>Subtotal before tax and charges.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Discount amount.</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Tax amount.</summary>
    public decimal TaxAmount { get; set; }

    /// <summary>Freight / shipping charges.</summary>
    public decimal FreightAmount { get; set; }

    /// <summary>Miscellaneous charges.</summary>
    public decimal MiscellaneousAmount { get; set; }

    /// <summary>Total order amount.</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>Total amount received to date.</summary>
    public decimal ReceivedAmount { get; set; }

    /// <summary>Total amount invoiced to date.</summary>
    public decimal InvoicedAmount { get; set; }

    /// <summary>Indicates if partial receipts are allowed.</summary>
    public bool AllowPartialReceipt { get; set; } = true;

    /// <summary>Requires confirmation from vendor.</summary>
    public bool RequiresConfirmation { get; set; }

    /// <summary>Whether vendor has confirmed the order.</summary>
    public bool IsConfirmed { get; set; }

    /// <summary>Confirmation date.</summary>
    public DateTime? ConfirmedDate { get; set; }

    /// <summary>Header-level notes printed on PO.</summary>
    public string? Notes { get; set; }

    /// <summary>Internal notes not visible to vendor.</summary>
    public string? InternalNotes { get; set; }

    /// <summary>Cancellation reason.</summary>
    public string? CancellationReason { get; set; }

    // Navigation properties
    public virtual Company Company { get; set; } = null!;
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual ICollection<PurchaseOrderLine> Lines { get; set; } = [];
    public virtual ICollection<PurchaseReceipt> Receipts { get; set; } = [];
}
