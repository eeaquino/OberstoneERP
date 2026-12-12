namespace OberstoneERP.Modules.Purchasing.PurchaseQuotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents a Request for Quote (RFQ) sent to vendors to obtain pricing and terms
/// for specified items or services.
/// </summary>
public class RequestForQuote : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>Unique RFQ number.</summary>
    public string RfqNumber { get; set; } = string.Empty;

    /// <summary>Title / subject of the RFQ.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Status of the RFQ.</summary>
    public PurchaseQuoteStatus Status { get; set; } = PurchaseQuoteStatus.Draft;

    /// <summary>Date RFQ was issued to vendors.</summary>
    public DateTime? IssuedDate { get; set; }

    /// <summary>Deadline for vendor responses.</summary>
    public DateTime? ResponseDeadline { get; set; }

    /// <summary>Buyer / purchasing agent.</summary>
    public Guid? BuyerId { get; set; }

    /// <summary>Department requesting the quote.</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>Currency for comparison.</summary>
    public Guid CurrencyId { get; set; }

    /// <summary>Delivery location.</summary>
    public string? DeliveryAddressLine1 { get; set; }
    public string? DeliveryAddressLine2 { get; set; }
    public string? DeliveryCity { get; set; }
    public string? DeliveryStateProvince { get; set; }
    public string? DeliveryPostalCode { get; set; }
    public string? DeliveryCountryCode { get; set; }

    /// <summary>Terms and conditions.</summary>
    public string? TermsAndConditions { get; set; }

    /// <summary>Special instructions for vendors.</summary>
    public string? Instructions { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<RfqLine> Lines { get; set; } = [];
    public virtual ICollection<RfqVendor> Vendors { get; set; } = [];
    public virtual ICollection<VendorQuote> VendorQuotes { get; set; } = [];
}
