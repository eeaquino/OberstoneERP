namespace OberstoneERP.Modules.Purchasing.PurchaseQuotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Associates a vendor with an RFQ (which vendors were invited to quote).
/// </summary>
public class RfqVendor : BaseEntity
{
    public Guid RequestForQuoteId { get; set; }
    public Guid VendorId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Date vendor was invited.</summary>
    public DateTime? InvitedDate { get; set; }

    /// <summary>Whether the vendor acknowledged receipt.</summary>
    public bool Acknowledged { get; set; }

    /// <summary>Date vendor acknowledged.</summary>
    public DateTime? AcknowledgedDate { get; set; }

    /// <summary>Whether the vendor declined to quote.</summary>
    public bool Declined { get; set; }

    /// <summary>Reason for declining.</summary>
    public string? DeclineReason { get; set; }

    // Navigation
    public virtual RequestForQuote RequestForQuote { get; set; } = null!;
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
