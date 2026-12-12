namespace OberstoneERP.Modules.Inventory.LotSerial.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Represents a unique serial number for serial-tracked items.
/// Each serial number is unique within a company for a given item.
/// </summary>
public class SerialNumber : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }

    /// <summary>Unique serial number identifier.</summary>
    public string SerialCode { get; set; } = string.Empty;

    /// <summary>Description or notes about this serial.</summary>
    public string? Description { get; set; }

    /// <summary>Status of this serial number.</summary>
    public SerialStatus Status { get; set; } = SerialStatus.Available;

    /// <summary>Current warehouse where this serial is located.</summary>
    public Guid? CurrentWarehouseId { get; set; }

    /// <summary>Current bin where this serial is located.</summary>
    public Guid? CurrentBinId { get; set; }

    /// <summary>Lot number this serial belongs to (if both lot and serial tracked).</summary>
    public Guid? LotId { get; set; }

    /// <summary>Manufacturing date.</summary>
    public DateTime? ManufacturingDate { get; set; }

    /// <summary>Expiry date.</summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>Warranty expiration date.</summary>
    public DateTime? WarrantyExpiryDate { get; set; }

    /// <summary>Date received.</summary>
    public DateTime? ReceivedDate { get; set; }

    /// <summary>Date shipped/sold.</summary>
    public DateTime? ShippedDate { get; set; }

    /// <summary>Receipt reference.</summary>
    public string? ReceiptReference { get; set; }

    /// <summary>Shipment reference.</summary>
    public string? ShipmentReference { get; set; }

    /// <summary>Customer ID if sold/shipped.</summary>
    public Guid? CustomerId { get; set; }

    /// <summary>Vendor/Supplier ID.</summary>
    public Guid? VendorId { get; set; }

    /// <summary>Supplier serial number.</summary>
    public string? SupplierSerialNumber { get; set; }

    /// <summary>Indicates if this serial is on hold.</summary>
    public bool IsOnHold { get; set; }

    /// <summary>Reason for hold.</summary>
    public string? HoldReason { get; set; }

    /// <summary>Parent serial number (for assemblies/kit tracking).</summary>
    public Guid? ParentSerialId { get; set; }

    /// <summary>Attribute fields for custom serial properties.</summary>
    public string? Attribute1 { get; set; }
    public string? Attribute2 { get; set; }
    public string? Attribute3 { get; set; }
    public string? Attribute4 { get; set; }
    public string? Attribute5 { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Item Item { get; set; } = null!;
    public virtual LotNumber? Lot { get; set; }
    public virtual SerialNumber? ParentSerial { get; set; }
    public virtual ICollection<SerialNumber> ChildSerials { get; set; } = [];
}

public enum SerialStatus
{
    Available = 0,
    Reserved = 1,
    InTransit = 2,
    Shipped = 3,
    Installed = 4,
    Returned = 5,
    Scrapped = 6,
    OnHold = 7,
    InRepair = 8,
    Lost = 9
}
