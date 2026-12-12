namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a return of goods to a vendor (return to supplier).
/// Separate from VendorDebitNote which is a financial document reducing AP.
/// A return authorizes the physical return of goods.
/// </summary>
public class VendorReturn : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid VendorId { get; set; }
    public Guid? OriginalInvoiceId { get; set; }
    public string ReturnNumber { get; set; } = string.Empty;
    public DateTime ReturnDate { get; set; }
    public ReturnReason Reason { get; set; }
    public string? Reference { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1;
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public VendorReturnStatus Status { get; set; } = VendorReturnStatus.Draft;
    public DateTime? ShippedDate { get; set; }
    public string? TrackingNumber { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Vendor Vendor { get; set; } = null!;
    public virtual VendorInvoice? OriginalInvoice { get; set; }
    public virtual Currency Currency { get; set; } = null!;
    public virtual ICollection<VendorReturnLine> Lines { get; set; } = [];
}

public enum ReturnReason
{
    Defective = 0,
    WrongItem = 1,
    OverShipped = 2,
    QualityIssue = 3,
    DamagedInTransit = 4,
    NotAsOrdered = 5,
    Expired = 6,
    Other = 99
}

public enum VendorReturnStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Shipped = 3,
    ReceivedByVendor = 4,
    Completed = 5,
    Void = 6
}