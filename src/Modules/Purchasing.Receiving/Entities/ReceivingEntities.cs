namespace OberstoneERP.Modules.Purchasing.Receiving.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

public class PurchaseReceipt : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid PurchaseOrderId { get; set; }
    public Guid VendorId { get; set; }
    public DateTime ReceiptDate { get; set; }
    public ReceiptStatus Status { get; set; } = ReceiptStatus.Received;
    public string? PackingSlipNumber { get; set; }
    public string? BillOfLading { get; set; }
    public string? Notes { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<PurchaseReceiptLine> Lines { get; set; } = [];
}

public class PurchaseReceiptLine : BaseEntity
{
    public Guid PurchaseReceiptId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    public Guid ItemId { get; set; }
    public decimal QuantityReceived { get; set; }
    public decimal QuantityAccepted { get; set; }
    public decimal QuantityRejected { get; set; }
    public string? RejectionReason { get; set; }
    public bool Inspected { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PurchaseReceipt PurchaseReceipt { get; set; } = null!;
}

public enum ReceiptStatus { Received = 0, Inspected = 1, Accepted = 2, PartiallyRejected = 3, Rejected = 4 }
