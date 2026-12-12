namespace OberstoneERP.Modules.Purchasing.PurchaseOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on a purchase receipt.
/// </summary>
public class PurchaseReceiptLine : BaseEntity
{
    /// <summary>Parent receipt.</summary>
    public Guid PurchaseReceiptId { get; set; }

    /// <summary>Company.</summary>
    public Guid CompanyId { get; set; }

    /// <summary>Reference to the PO line being received against.</summary>
    public Guid? PurchaseOrderLineId { get; set; }

    /// <summary>Item being received.</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Line number.</summary>
    public int LineNumber { get; set; }

    /// <summary>Item code.</summary>
    public string? ItemCode { get; set; }

    /// <summary>Description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Quantity received.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Unit of measure.</summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>Location/bin where received.</summary>
    public Guid? LocationId { get; set; }

    /// <summary>Lot number if applicable.</summary>
    public string? LotNumber { get; set; }

    /// <summary>Serial numbers received (comma-separated).</summary>
    public string? SerialNumbers { get; set; }

    /// <summary>Expiry date for shelf-life items.</summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>Whether this line passed inspection.</summary>
    public bool? InspectionPassed { get; set; }

    /// <summary>Inspection notes.</summary>
    public string? InspectionNotes { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual PurchaseReceipt PurchaseReceipt { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
