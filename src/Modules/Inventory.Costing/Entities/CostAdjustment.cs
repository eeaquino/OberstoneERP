namespace OberstoneERP.Modules.Inventory.Costing.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;


/// <summary>
/// Records cost adjustments made to inventory values.
/// Each adjustment references a user-defined CostAdjustmentType that determines
/// the GL offset account — inventory value is transferred from the inventory GL
/// to the type's designated offset account (or an override account on this adjustment).
/// </summary>
public class CostAdjustment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? WarehouseId { get; set; }

    /// <summary>User-defined adjustment type that determines GL behavior.</summary>
    public Guid CostAdjustmentTypeId { get; set; }

    /// <summary>Adjustment number (auto-generated).</summary>
    public string AdjustmentNumber { get; set; } = string.Empty;

    /// <summary>Date of adjustment.</summary>
    public DateTime AdjustmentDate { get; set; }

    /// <summary>Reference to source document.</summary>
    public string? Reference { get; set; }

    /// <summary>Quantity affected by this adjustment.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Previous unit cost before adjustment.</summary>
    public decimal PreviousUnitCost { get; set; }

    /// <summary>New unit cost after adjustment.</summary>
    public decimal NewUnitCost { get; set; }

    /// <summary>Total adjustment value (Quantity * (NewUnitCost - PreviousUnitCost)).</summary>
    public decimal AdjustmentValue { get; set; }

    /// <summary>Override GL offset account. If null, uses the CostAdjustmentType's default.</summary>
    public Guid? OffsetAccountId { get; set; }

    /// <summary>GL journal entry ID if posted.</summary>
    public Guid? JournalEntryId { get; set; }

    /// <summary>Indicates if this adjustment has been posted to GL.</summary>
    public bool IsPosted { get; set; }

    /// <summary>Reason for the adjustment.</summary>
    public string? Reason { get; set; }

    /// <summary>Approved by user ID.</summary>
    public Guid? ApprovedBy { get; set; }

    /// <summary>Date approved.</summary>
    public DateTime? ApprovedAt { get; set; }



    public virtual CostAdjustmentType CostAdjustmentType { get; set; } = null!;
}
