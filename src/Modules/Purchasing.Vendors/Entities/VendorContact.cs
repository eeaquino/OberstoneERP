namespace OberstoneERP.Modules.Purchasing.Vendors.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

/// <summary>
/// Represents a contact person associated with a vendor.
/// Multiple contacts can be associated with a single vendor for different purposes.
/// Contact types are user-configurable via the ContactType entity, allowing
/// unlimited industry-specific role definitions instead of hardcoded booleans.
/// </summary>
public class VendorContact : BaseEntity
{
    /// <summary>
    /// Reference to the core Vendor entity.
    /// </summary>
    public Guid VendorId { get; set; }

    /// <summary>
    /// Company this record belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// User-configurable contact type (e.g., "Primary Purchasing", "Accounts Payable", "Quality").
    /// Replaces the previous hardcoded boolean flags (IsPrimaryPurchasing, IsPrimaryAP, IsPrimaryQuality).
    /// Users can create any contact types needed for their industry.
    /// </summary>
    public Guid? ContactTypeId { get; set; }

    /// <summary>
    /// Whether this is the default/primary contact for the vendor.
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Contact full name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Job title / position.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Department.
    /// </summary>
    public string? Department { get; set; }

    /// <summary>
    /// Email address.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// Phone number.
    /// </summary>
    public string? Phone { get; set; }

    /// <summary>
    /// Mobile number.
    /// </summary>
    public string? Mobile { get; set; }

    /// <summary>
    /// Whether this contact should receive purchase orders.
    /// </summary>
    public bool ReceivesPurchaseOrders { get; set; }

    /// <summary>
    /// Whether this contact should receive RFQs.
    /// </summary>
    public bool ReceivesRFQs { get; set; }

    /// <summary>
    /// Whether this contact is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Notes about this contact.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ContactType? ContactType { get; set; }
}
