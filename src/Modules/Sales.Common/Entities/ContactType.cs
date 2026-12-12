namespace OberstoneERP.Modules.Sales.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// User-configurable contact type for classifying vendor and customer contacts.
/// Examples: "Primary Purchasing", "Accounts Payable", "Quality", "Sales Representative",
/// "Technical Support", "Shipping", "Billing", etc.
/// Users can create any contact types needed for their industry.
/// </summary>
public class ContactType : BaseEntity
{
    /// <summary>
    /// Company this contact type belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Unique code for the contact type (e.g., "PRIMARY_AP", "SALES_REP").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name of the contact type (e.g., "Primary Accounts Payable Contact").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of when this contact type is used.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Whether this contact type applies to vendor contacts.
    /// </summary>
    public bool IsForVendors { get; set; } = true;

    /// <summary>
    /// Whether this contact type applies to customer contacts.
    /// </summary>
    public bool IsForCustomers { get; set; } = true;

    /// <summary>
    /// Whether this is a system-default contact type (not deletable by users).
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// Whether this contact type is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Sort order for display purposes.
    /// </summary>
    public int SortOrder { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
}
