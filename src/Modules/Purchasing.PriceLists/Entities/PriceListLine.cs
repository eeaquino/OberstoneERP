namespace OberstoneERP.Modules.Purchasing.PriceLists.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents a line item in a price list, containing the item and its pricing information
/// including volume discount tiers.
/// </summary>
public class PriceListLine : BaseEntity
{
    public Guid PriceListId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Item in the price list.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Item code at time of entry.</summary>
    public string? ItemCode { get; set; }

    /// <summary>Vendor's item number.</summary>
    public string? VendorItemNumber { get; set; }

    /// <summary>Base unit price.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Unit of measure for this price.</summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>Minimum quantity for this price to apply.</summary>
    public decimal? MinimumQuantity { get; set; }

    /// <summary>Maximum quantity for this price tier.</summary>
    public decimal? MaximumQuantity { get; set; }

    /// <summary>Effective from date for this line.</summary>
    public DateTime? EffectiveFrom { get; set; }

    /// <summary>Effective to date for this line.</summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Whether this line is active.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Notes for this line.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual PriceList PriceList { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Inventory.Items.Entities.Item Item { get; set; } = null!;
    public virtual ICollection<VolumeDiscount> VolumeDiscounts { get; set; } = [];
}
