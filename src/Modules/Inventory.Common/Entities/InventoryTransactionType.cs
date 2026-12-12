namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an inventory transaction type that categorizes inventory movements.
/// Used for tracking the nature of each stock movement.
/// </summary>
public class InventoryTransactionType : BaseEntity
{
    /// <summary>Unique code for the transaction type (e.g., "PO-RECEIPT", "SO-SHIP").</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Direction of the inventory movement.</summary>
    public InventoryDirection Direction { get; set; }

    /// <summary>Category of the transaction for reporting purposes.</summary>
    public TransactionCategory Category { get; set; } = TransactionCategory.Adjustment;

    /// <summary>Indicates if this transaction type affects financial inventory value.</summary>
    public bool AffectsFinancialValue { get; set; } = true;

    /// <summary>Indicates if this transaction type updates quantity on hand.</summary>
    public bool AffectsQuantityOnHand { get; set; } = true;

    /// <summary>Number sequence code for auto-numbering transactions of this type.</summary>
    public string? NumberSequenceCode { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public enum InventoryDirection
{
    Inbound = 0,
    Outbound = 1,
    Internal = 2
}

public enum TransactionCategory
{
    PurchaseReceipt = 0,
    PurchaseReturn = 1,
    SalesShipment = 2,
    SalesReturn = 3,
    TransferIn = 4,
    TransferOut = 5,
    ProductionReceipt = 6,
    ProductionConsumption = 7,
    Adjustment = 8,
    CycleCountAdjustment = 9,
    PhysicalInventoryAdjustment = 10,
    Scrap = 11,
    QualityInspection = 12,
    KanbanReplenishment = 13,
    SubcontractReceipt = 14,
    SubcontractConsumption = 15,
    OpeningBalance = 16,
    Other = 99
}
