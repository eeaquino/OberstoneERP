namespace OberstoneERP.Modules.Purchasing.Vendors.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Extended purchasing information for a vendor, supplementing the core Vendor entity
/// from Accounts Payable with procurement-specific data such as performance metrics,
/// purchasing contacts, and default delivery settings.
/// </summary>
public class VendorPurchasing : BaseEntity
{
    /// <summary>
    /// Reference to the core Vendor entity in Accounts Payable.
    /// </summary>
    public Guid VendorId { get; set; }

    /// <summary>
    /// Company this record belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Default shipping method for this vendor.
    /// </summary>
    public Guid? DefaultShippingMethodId { get; set; }

    /// <summary>
    /// Default receiving site for deliveries.
    /// </summary>
    public Guid? DefaultReceivingSiteId { get; set; }

    /// <summary>
    /// Default receiving warehouse.
    /// </summary>
    public Guid? DefaultReceivingWarehouseId { get; set; }

    /// <summary>
    /// Primary purchasing contact name.
    /// </summary>
    public string? PurchasingContactName { get; set; }

    /// <summary>
    /// Purchasing contact email.
    /// </summary>
    public string? PurchasingContactEmail { get; set; }

    /// <summary>
    /// Purchasing contact phone.
    /// </summary>
    public string? PurchasingContactPhone { get; set; }

    /// <summary>
    /// Quality contact name.
    /// </summary>
    public string? QualityContactName { get; set; }

    /// <summary>
    /// Quality contact email.
    /// </summary>
    public string? QualityContactEmail { get; set; }

    /// <summary>
    /// Logistics contact name.
    /// </summary>
    public string? LogisticsContactName { get; set; }

    /// <summary>
    /// Logistics contact email.
    /// </summary>
    public string? LogisticsContactEmail { get; set; }

    /// <summary>
    /// Account manager assigned to this vendor.
    /// </summary>
    public Guid? AccountManagerId { get; set; }

    /// <summary>
    /// Average procurement lead time in days (calculated).
    /// </summary>
    public decimal? AverageLeadTimeDays { get; set; }

    /// <summary>
    /// On-time delivery percentage (0-100).
    /// </summary>
    public decimal? OnTimeDeliveryPercent { get; set; }

    /// <summary>
    /// Quality acceptance percentage (0-100).
    /// </summary>
    public decimal? QualityAcceptancePercent { get; set; }

    /// <summary>
    /// Average days to respond to RFQs.
    /// </summary>
    public decimal? AverageQuoteResponseDays { get; set; }

    /// <summary>
    /// Total number of purchase orders placed with this vendor.
    /// </summary>
    public int TotalPurchaseOrders { get; set; }

    /// <summary>
    /// Total value of purchases from this vendor.
    /// </summary>
    public decimal TotalPurchaseValue { get; set; }

    /// <summary>
    /// Date of last purchase order.
    /// </summary>
    public DateTime? LastOrderDate { get; set; }

    /// <summary>
    /// Minimum order value required by vendor.
    /// </summary>
    public decimal? MinimumOrderValue { get; set; }

    /// <summary>
    /// Vendor's internal customer number for our company.
    /// </summary>
    public string? VendorCustomerNumber { get; set; }

    /// <summary>
    /// Certification / compliance information (ISO, etc.).
    /// </summary>
    public string? Certifications { get; set; }

    /// <summary>
    /// Diversity classification (MBE, WBE, etc.).
    /// </summary>
    public string? DiversityClassification { get; set; }

    /// <summary>
    /// Whether this vendor requires quality inspection on receipt.
    /// </summary>
    public bool RequiresInspection { get; set; }

    /// <summary>
    /// Whether this vendor is approved for purchasing.
    /// </summary>
    public bool IsApproved { get; set; } = true;

    /// <summary>
    /// Date of last vendor performance review.
    /// </summary>
    public DateTime? LastReviewDate { get; set; }

    /// <summary>
    /// Notes for purchasing department.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
