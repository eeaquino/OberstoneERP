namespace OberstoneERP.Modules.Inventory.CycleCount.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Individual line in a physical inventory session.
/// Records the counting of a specific item/bin combination during physical inventory.
/// </summary>
public class PhysicalInventoryLine : BaseEntity
{
    public Guid PhysicalInventorySessionId { get; set; }
    public Guid CompanyId { get; set; }

    public int LineNumber { get; set; }

    /// <summary>Physical inventory tag number (if tags are used).</summary>
    public string? TagNumber { get; set; }

    public PhysicalInventoryLineStatus Status { get; set; } = PhysicalInventoryLineStatus.Pending;

    public Guid? ItemId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? StorageBinId { get; set; }
    public Guid? LotId { get; set; }
    public Guid? SerialId { get; set; }

    // System values
    public decimal SystemQuantity { get; set; }
    public decimal SystemUnitCost { get; set; }
    public decimal SystemValue { get; set; }

    // Counted values
    public decimal? CountedQuantity { get; set; }
    public Guid? CountedBy { get; set; }
    public DateTime? CountedAt { get; set; }

    // Verification count
    public decimal? VerifiedQuantity { get; set; }
    public Guid? VerifiedBy { get; set; }
    public DateTime? VerifiedAt { get; set; }

    // Final
    public decimal? FinalQuantity { get; set; }
    public decimal? FinalUnitCost { get; set; }
    public decimal? QuantityVariance { get; set; }
    public decimal? ValueVariance { get; set; }

    public string? CountNotes { get; set; }
    public string? AdjustmentReason { get; set; }

    // Navigation
    public virtual PhysicalInventorySession PhysicalInventorySession { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum PhysicalInventoryLineStatus
{
    Pending = 0,
    Counting = 1,
    Counted = 2,
    VerificationRequired = 3,
    Verified = 4,
    AdjustmentPosted = 5,
    Skipped = 6
}
