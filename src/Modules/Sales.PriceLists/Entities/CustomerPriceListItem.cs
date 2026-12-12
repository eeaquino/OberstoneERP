namespace OberstoneERP.Modules.Sales.PriceLists.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item in a customer price list, including the item,
/// pricing, and minimum order quantity (MOQ) information.
/// </summary>
public class CustomerPriceListItem : BaseEntity
{
    /// <summary>
    /// Parent price list.
    /// </summary>
    public Guid CustomerPriceListId { get; set; }

    /// <summary>
    /// Company.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Item in the price list.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Item code at time of entry (denormalized).
    /// </summary>
    public string? ItemCode { get; set; }

    /// <summary>
    /// Customer's item number / reference.
    /// </summary>
    public string? CustomerItemNumber { get; set; }

    /// <summary>
    /// Base unit price in the price list currency.
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Unit of measure for this price.
    /// </summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>
    /// Minimum order quantity for this item. Order must meet or exceed this quantity.
    /// </summary>
    public decimal? MinimumOrderQuantity { get; set; }

    /// <summary>
    /// Order quantity multiple. Orders must be in multiples of this value.
    /// </summary>
    public decimal? OrderQuantityMultiple { get; set; }

    /// <summary>
    /// Maximum order quantity (null = no maximum).
    /// </summary>
    public decimal? MaximumOrderQuantity { get; set; }

    /// <summary>
    /// Lead time in days for this item for this customer.
    /// </summary>
    public int? LeadTimeDays { get; set; }

    /// <summary>
    /// Whether this line is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Effective from date for this specific line.
    /// </summary>
    public DateTime? EffectiveFrom { get; set; }

    /// <summary>
    /// Effective to date for this specific line.
    /// </summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>
    /// Notes for this line.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual CustomerPriceList CustomerPriceList { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Inventory.Items.Entities.Item Item { get; set; } = null!;
    public virtual ICollection<CustomerVolumeDiscount> VolumeDiscounts { get; set; } = [];
}
