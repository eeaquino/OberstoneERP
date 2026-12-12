namespace OberstoneERP.Modules.Sales.PriceLists.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a volume discount tier for a customer price list line.
/// Allows defining quantity breaks with progressively discounted pricing.
/// </summary>
public class CustomerVolumeDiscount : BaseEntity
{
    /// <summary>
    /// Parent price list line.
    /// </summary>
    public Guid CustomerPriceListItemId { get; set; }

    /// <summary>
    /// Company.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Minimum quantity for this tier.
    /// </summary>
    public decimal MinimumQuantity { get; set; }

    /// <summary>
    /// Maximum quantity for this tier (null = unlimited).
    /// </summary>
    public decimal? MaximumQuantity { get; set; }

    /// <summary>
    /// Discounted unit price at this tier.
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Discount percent from base price.
    /// </summary>
    public decimal? DiscountPercent { get; set; }

    /// <summary>
    /// Discount amount off base price.
    /// </summary>
    public decimal? DiscountAmount { get; set; }

    /// <summary>
    /// Whether this tier is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Tier label (e.g., "Small", "Medium", "Bulk").
    /// </summary>
    public string? TierLabel { get; set; }

    /// <summary>
    /// Notes.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual CustomerPriceListItem CustomerPriceListItem { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
