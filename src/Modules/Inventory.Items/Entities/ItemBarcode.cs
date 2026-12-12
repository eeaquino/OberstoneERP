namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a barcode associated with an item.
/// Supports multiple barcode formats (UPC, EAN, Code128, QR, etc.) per item.
/// </summary>
public class ItemBarcode : BaseEntity
{
    public Guid ItemId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Barcode value (the actual encoded data).</summary>
    public string Barcode { get; set; } = string.Empty;

    /// <summary>Barcode symbology/type.</summary>
    public BarcodeType BarcodeType { get; set; } = BarcodeType.Code128;

    /// <summary>Quantity represented by this barcode (for case/pallet barcodes).</summary>
    public decimal? Quantity { get; set; }

    /// <summary>Unit of measure for the quantity.</summary>
    public Guid? UomId { get; set; }

    /// <summary>Indicates if this is the primary/default barcode.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Description for this barcode entry.</summary>
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public virtual Item Item { get; set; } = null!;
}

public enum BarcodeType
{
    UPC_A = 0,
    UPC_E = 1,
    EAN_8 = 2,
    EAN_13 = 3,
    Code128 = 4,
    Code39 = 5,
    QRCode = 6,
    DataMatrix = 7,
    ITF14 = 8,
    GS1_128 = 9,
    Custom = 99
}
