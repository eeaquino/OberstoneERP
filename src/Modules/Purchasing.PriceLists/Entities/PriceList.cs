namespace OberstoneERP.Modules.Purchasing.PriceLists.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents a price list header. Price lists are catalogs of items with their pricing,
/// used for both purchasing (vendor price lists) and sales (customer price lists).
/// </summary>
public class PriceList : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Unique price list code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Name / description of the price list.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Type of price list.</summary>
    public PriceListType Type { get; set; } = PriceListType.Purchase;

    /// <summary>Status.</summary>
    public PriceListStatus Status { get; set; } = PriceListStatus.Draft;

    /// <summary>Currency for this price list.</summary>
    public Guid CurrencyId { get; set; }

    /// <summary>Vendor this price list belongs to (for purchase price lists).</summary>
    public Guid? VendorId { get; set; }

    /// <summary>Effective start date.</summary>
    public DateTime? EffectiveFrom { get; set; }

    /// <summary>Effective end date / expiry.</summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Whether the price includes tax.</summary>
    public bool IsTaxInclusive { get; set; }

    /// <summary>Whether this price list is the default for its type.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Priority when multiple price lists apply.</summary>
    public int Priority { get; set; }

    /// <summary>Terms and conditions.</summary>
    public string? TermsAndConditions { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Finance.AccountsPayable.Entities.Vendor? Vendor { get; set; }
    public virtual ICollection<PriceListLine> Lines { get; set; } = [];
}
