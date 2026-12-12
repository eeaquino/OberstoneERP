namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents payment terms that define when payment is due.
/// </summary>
public class PaymentTerms : BaseEntity
{
    /// <summary>
    /// Unique code identifying the payment terms (e.g., "NET30", "NET60").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name for the payment terms (e.g., "Net 30 Days").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of the payment terms.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Number of days until payment is due.
    /// </summary>
    public int DueDays { get; set; }

    /// <summary>
    /// Discount percentage offered for early payment.
    /// </summary>
    public decimal DiscountPercentage { get; set; }

    /// <summary>
    /// Number of days within which the discount is applicable.
    /// </summary>
    public int DiscountDays { get; set; }

    /// <summary>
    /// Indicates whether the payment terms are active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // Foreign keys
    public Guid CompanyId { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
