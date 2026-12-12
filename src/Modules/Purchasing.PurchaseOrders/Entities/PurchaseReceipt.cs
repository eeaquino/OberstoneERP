namespace OberstoneERP.Modules.Purchasing.PurchaseOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Represents a receipt of goods against a purchase order.
/// </summary>
public class PurchaseReceipt : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? WarehouseId { get; set; }

    /// <summary>Parent purchase order.</summary>
    public Guid PurchaseOrderId { get; set; }

    /// <summary>Vendor.</summary>
    public Guid VendorId { get; set; }

    /// <summary>Unique receipt number.</summary>
    public string ReceiptNumber { get; set; } = string.Empty;

    /// <summary>Status of the receipt.</summary>
    public PurchaseReceiptStatus Status { get; set; } = PurchaseReceiptStatus.Draft;

    /// <summary>Date goods were received.</summary>
    public DateTime? ReceiptDate { get; set; }

    /// <summary>Expected arrival date.</summary>
    public DateTime? ExpectedDate { get; set; }

    /// <summary>Packing slip number from vendor.</summary>
    public string? PackingSlipNumber { get; set; }

    /// <summary>Bill of lading number.</summary>
    public string? BillOfLadingNumber { get; set; }

    /// <summary>Carrier name.</summary>
    public string? Carrier { get; set; }

    /// <summary>Tracking number.</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>Whether inspection is required.</summary>
    public bool RequiresInspection { get; set; }

    /// <summary>Inspection status.</summary>
    public string? InspectionStatus { get; set; }

    /// <summary>Person who received the goods.</summary>
    public Guid? ReceivedBy { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual PurchaseOrder PurchaseOrder { get; set; } = null!;
    public virtual Finance.AccountsPayable.Entities.Vendor Vendor { get; set; } = null!;
    public virtual ICollection<PurchaseReceiptLine> Lines { get; set; } = [];
}
