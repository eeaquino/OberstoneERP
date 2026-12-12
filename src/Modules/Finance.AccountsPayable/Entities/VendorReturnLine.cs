namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a line item on a vendor return document.
/// </summary>
public class VendorReturnLine : BaseEntity
{
    public Guid VendorReturnId { get; set; }
    public int LineNumber { get; set; }
    public string? ItemCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public string? UnitOfMeasure { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal NetAmount { get; set; }
    public Guid? TaxCodeId { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid AccountId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual VendorReturn VendorReturn { get; set; } = null!;
    public virtual Account Account { get; set; } = null!;
}