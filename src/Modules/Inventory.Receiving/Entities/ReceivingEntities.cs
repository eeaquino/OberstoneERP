namespace OberstoneERP.Modules.Inventory.Receiving.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;

public class GoodsReceipt : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid? PurchaseOrderId { get; set; }
    public Guid WarehouseId { get; set; }
    public DateTime ReceiptDate { get; set; }
    public ReceiptStatus Status { get; set; } = ReceiptStatus.Pending;
    public string? CarrierName { get; set; }
    public string? TrackingNumber { get; set; }
    public string? Notes { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<GoodsReceiptLine> Lines { get; set; } = [];
}

public class GoodsReceiptLine : BaseEntity
{
    public Guid GoodsReceiptId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public decimal QuantityReceived { get; set; }
    public decimal QuantityOrdered { get; set; }
    public Guid? BinLocationId { get; set; }
    public string? LotNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsInspected { get; set; }
    public InspectionResult? InspectionResult { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual GoodsReceipt GoodsReceipt { get; set; } = null!;
}

public enum ReceiptStatus { Pending = 0, Partial = 1, Completed = 2, Inspected = 3, Closed = 4 }
public enum InspectionResult { Passed = 0, Failed = 1, Conditional = 2 }
