namespace OberstoneERP.Modules.Purchasing.ApprovedVendorItems.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents an approved vendor-item relationship. Tracks which vendors are approved
/// to supply specific items, along with pricing, MOQ, lead times, and performance data.
/// A single item can have multiple approved vendors (primary, secondary, etc.).
/// </summary>
public class ApprovedVendorItem : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid VendorId { get; set; }
    public Guid ItemId { get; set; }

    /// <summary>Status of this vendor-item approval.</summary>
    public ApprovedVendorItemStatus Status { get; set; } = ApprovedVendorItemStatus.Active;

    /// <summary>Vendor's part number for this item.</summary>
    public string? VendorItemNumber { get; set; }

    /// <summary>Vendor's description of the item.</summary>
    public string? VendorItemDescription { get; set; }

    /// <summary>Approval date.</summary>
    public DateTime? ApprovalDate { get; set; }

    /// <summary>Expiry date for conditional approvals.</summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>Person who approved this vendor-item relationship.</summary>
    public Guid? ApprovedBy { get; set; }

    /// <summary>Minimum order quantity required by vendor.</summary>
    public decimal? MinimumOrderQuantity { get; set; }

    /// <summary>Order multiple quantity (must order in multiples of X).</summary>
    public decimal? OrderMultipleQuantity { get; set; }

    /// <summary>Maximum order quantity per order.</summary>
    public decimal? MaximumOrderQuantity { get; set; }

    /// <summary>Annual volume commitment.</summary>
    public decimal? AnnualVolumeQuantity { get; set; }

    /// <summary>Normal procurement lead time in days.</summary>
    public int? LeadTimeDays { get; set; }

    /// <summary>Minimum lead time in days (expedited).</summary>
    public int? MinimumLeadTimeDays { get; set; }

    /// <summary>Maximum lead time in days (worst case).</summary>
    public int? MaximumLeadTimeDays { get; set; }

    /// <summary>Standard unit cost from this vendor.</summary>
    public decimal? StandardUnitCost { get; set; }

    /// <summary>Last purchase price from this vendor.</summary>
    public decimal? LastPurchasePrice { get; set; }

    /// <summary>Date of last purchase.</summary>
    public DateTime? LastPurchaseDate { get; set; }

    /// <summary>On-time delivery percentage for this item.</summary>
    public decimal? OnTimeDeliveryPercent { get; set; }

    /// <summary>Quality acceptance rate for this item.</summary>
    public decimal? QualityAcceptancePercent { get; set; }

    /// <summary>Total quantity purchased.</summary>
    public decimal? TotalPurchasedQuantity { get; set; }

    /// <summary>Total value purchased.</summary>
    public decimal? TotalPurchasedValue { get; set; }

    /// <summary>Whether this is the primary/ preferred source for this item.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Priority ranking among approved vendors for this item.</summary>
    public int Priority { get; set; }

    /// <summary>Packaging unit quantity (e.g., 12 per box).</summary>
    public decimal? PackagingUnitQuantity { get; set; }

    /// <summary>Packaging unit description (e.g., "Box", "Pallet").</summary>
    public string? PackagingUnitDescription { get; set; }

    /// <summary>Country of origin for the item from this vendor.</summary>
    public string? CountryOfOrigin { get; set; }

    /// <summary>Harmonized System (HS) code for customs.</summary>
    public string? HsCode { get; set; }

    /// <summary>Certificate of conformance required.</summary>
    public bool CoCRequired { get; set; }

    /// <summary>Certificate of analysis required.</summary>
    public bool CoARequired { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual Inventory.Items.Entities.Item Item { get; set; } = null!;
}
