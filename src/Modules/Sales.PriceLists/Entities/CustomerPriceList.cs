namespace OberstoneERP.Modules.Sales.PriceLists.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a customer-specific price list header.
/// Customer price lists define pricing agreements with specific customers,
/// including contract pricing, volume discounts, and special rates.
/// </summary>
public class CustomerPriceList : BaseEntity
{
    /// <summary>
    /// Company this record belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Customer this price list applies to.
    /// </summary>
    public Guid CustomerId { get; set; }

    /// <summary>
    /// Unique price list code.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Name / description of the price list.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Status of the price list.
    /// </summary>
    public CustomerPriceListStatus Status { get; set; } = CustomerPriceListStatus.Draft;

    /// <summary>
    /// Currency for this price list.
    /// </summary>
    public Guid CurrencyId { get; set; }

    /// <summary>
    /// Effective start date.
    /// </summary>
    public DateTime? EffectiveFrom { get; set; }

    /// <summary>
    /// Effective end date / expiry.
    /// </summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>
    /// Whether the price includes tax.
    /// </summary>
    public bool IsTaxInclusive { get; set; }

    /// <summary>
    /// Whether this is the default price list for this customer.
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>
    /// Priority when multiple price lists apply (higher = evaluated first).
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Customer's purchase order / agreement reference number.
    /// </summary>
    public string? AgreementReference { get; set; }

    /// <summary>
    /// Whether prices on this list are locked/frozen until the effective to date.
    /// </summary>
    public bool IsPriceLocked { get; set; }

    /// <summary>
    /// Terms and conditions specific to this price agreement.
    /// </summary>
    public string? TermsAndConditions { get; set; }

    /// <summary>
    /// Notes.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Finance.AccountsReceivable.Entities.Customer Customer { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual ICollection<CustomerPriceListItem> Lines { get; set; } = [];
}

/// <summary>
/// Status of a customer price list.
/// </summary>
public enum CustomerPriceListStatus
{
    Draft = 0,
    Active = 1,
    Expired = 2,
    Archived = 3,
    PendingApproval = 4
}
