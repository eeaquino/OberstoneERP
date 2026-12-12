namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a line item on a vendor debit note.
/// </summary>
public class VendorDebitNoteLine : BaseEntity
{
    /// <summary>
    /// Debit note this line belongs to.
    /// </summary>
    public Guid VendorDebitNoteId { get; set; }

    /// <summary>
    /// Line number within the debit note.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Item/product code (if applicable).
    /// </summary>
    public string? ItemCode { get; set; }

    /// <summary>
    /// Description of the line item.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Account ID for the debit.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Quantity.
    /// </summary>
    public decimal Quantity { get; set; } = 1;

    /// <summary>
    /// Unit of measure.
    /// </summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>
    /// Unit price.
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Net amount.
    /// </summary>
    public decimal NetAmount { get; set; }

    /// <summary>
    /// Tax code ID.
    /// </summary>
    public Guid? TaxCodeId { get; set; }

    /// <summary>
    /// Tax amount for this line.
    /// </summary>
    public decimal TaxAmount { get; set; }

    /// <summary>
    /// Total line amount including tax.
    /// </summary>
    public decimal TotalAmount { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual VendorDebitNote VendorDebitNote { get; set; } = null!;
    public virtual Account Account { get; set; } = null!;
}
