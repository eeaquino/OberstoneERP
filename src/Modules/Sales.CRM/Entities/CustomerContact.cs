namespace OberstoneERP.Modules.Sales.CRM.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

/// <summary>
/// Represents a contact person associated with a customer.
/// Multiple contacts can be associated with a single customer, each with a
/// user-configurable contact type to support unlimited industry-specific roles.
/// </summary>
public class CustomerContact : BaseEntity
{
    /// <summary>
    /// Reference to the core Customer entity.
    /// </summary>
    public Guid CustomerId { get; set; }

    /// <summary>
    /// Company this record belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// User-configurable contact type (e.g., "Primary Billing", "Shipping", "Technical").
    /// </summary>
    public Guid? ContactTypeId { get; set; }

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
    /// Whether this is the default/primary contact for the customer.
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Whether this contact should receive order confirmations.
    /// </summary>
    public bool ReceivesOrderConfirmations { get; set; }

    /// <summary>
    /// Whether this contact should receive shipping notifications.
    /// </summary>
    public bool ReceivesShippingNotifications { get; set; }

    /// <summary>
    /// Whether this contact should receive invoices.
    /// </summary>
    public bool ReceivesInvoices { get; set; }

    /// <summary>
    /// Whether this contact should receive statements.
    /// </summary>
    public bool ReceivesStatements { get; set; }

    /// <summary>
    /// Whether this contact should receive marketing communications.
    /// </summary>
    public bool ReceivesMarketing { get; set; }

    /// <summary>
    /// Whether this contact is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Notes about this contact.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Finance.AccountsReceivable.Entities.Customer Customer { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ContactType? ContactType { get; set; }
}
