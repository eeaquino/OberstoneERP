namespace OberstoneERP.Modules.Purchasing.PurchaseQuotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents a quote received from a vendor in response to an RFQ.
/// </summary>
public class VendorQuote : BaseEntity
{
    public Guid RequestForQuoteId { get; set; }
    public Guid VendorId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Unique quote number from vendor.</summary>
    public string? VendorQuoteNumber { get; set; }

    /// <summary>Status of this quote.</summary>
    public PurchaseQuoteStatus Status { get; set; } = PurchaseQuoteStatus.Received;

    /// <summary>Date quote was received.</summary>
    public DateTime? ReceivedDate { get; set; }

    /// <summary>Date quote expires.</summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>Currency of this quote.</summary>
    public Guid CurrencyId { get; set; }

    /// <summary>Exchange rate.</summary>
    public decimal ExchangeRate { get; set; } = 1m;

    /// <summary>Payment terms offered.</summary>
    public Guid? PaymentTermsId { get; set; }

    /// <summary>Lead time in days.</summary>
    public int? LeadTimeDays { get; set; }

    /// <summary>Shipping terms.</summary>
    public string? ShippingTerms { get; set; }

    /// <summary>Subtotal.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Tax amount.</summary>
    public decimal TaxAmount { get; set; }

    /// <summary>Shipping/freight amount.</summary>
    public decimal ShippingAmount { get; set; }

    /// <summary>Total quoted amount.</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>Whether this quote was awarded.</summary>
    public bool IsAwarded { get; set; }

    /// <summary>Date awarded.</summary>
    public DateTime? AwardedDate { get; set; }

    /// <summary>Ranking score for comparison.</summary>
    public decimal? Score { get; set; }

    /// <summary>General terms and conditions from vendor.</summary>
    public string? TermsAndConditions { get; set; }

    /// <summary>Cover letter or notes from vendor.</summary>
    public string? VendorNotes { get; set; }

    /// <summary>Internal evaluation notes.</summary>
    public string? InternalNotes { get; set; }

    // Navigation
    public virtual RequestForQuote RequestForQuote { get; set; } = null!;
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<VendorQuoteLine> Lines { get; set; } = [];
}
