namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a specific bin within a storage location.
/// Bins are the smallest unit of storage and are the targets for cycle counts by bin.
/// </summary>
public class StorageBin : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid StorageLocationId { get; set; }

    /// <summary>Unique bin code within the warehouse (e.g., "A-01-01-01").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Human-readable label or description.</summary>
    public string? Name { get; set; }

    /// <summary>Type of bin.</summary>
    public StorageBinType BinType { get; set; } = StorageBinType.Standard;

    /// <summary>Maximum weight capacity in kg.</summary>
    public decimal? MaxWeightCapacity { get; set; }

    /// <summary>Maximum volume capacity in cubic meters.</summary>
    public decimal? MaxVolumeCapacity { get; set; }

    /// <summary>Maximum number of distinct SKUs allowed in this bin.</summary>
    public int? MaxSkuCount { get; set; }

    /// <summary>Maximum quantity of any single item allowed.</summary>
    public decimal? MaxItemQuantity { get; set; }

    /// <summary>Bin verification status.</summary>
    public BinVerificationStatus VerificationStatus { get; set; } = BinVerificationStatus.Unverified;

    /// <summary>Date the bin was last verified/cycle counted.</summary>
    public DateTime? LastVerifiedAt { get; set; }

    /// <summary>Indicates if this bin is reserved for a specific item.</summary>
    public bool IsDedicated { get; set; }

    /// <summary>If dedicated, the item this bin is reserved for.</summary>
    public Guid? DedicatedItemId { get; set; }

    /// <summary>ABC classification for cycle counting priority.</summary>
    public BinAbcClass AbcClass { get; set; } = BinAbcClass.C;

    /// <summary>Cycle count interval in days (derived from ABC class but can be overridden).</summary>
    public int? CycleCountIntervalDays { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual StorageLocation StorageLocation { get; set; } = null!;
}

public enum StorageBinType
{
    Standard = 0,
    PickFace = 1,
    Overstock = 2,
    Receiving = 3,
    Shipping = 4,
    Quarantine = 5,
    Return = 6,
    Scrap = 7,
    Inspection = 8,
    Kanban = 9
}

public enum BinVerificationStatus
{
    Unverified = 0,
    Verified = 1,
    DiscrepancyFound = 2,
    RequiresRecount = 3
}

public enum BinAbcClass
{
    A = 0, // High value/frequency bins - counted most often
    B = 1, // Medium value/frequency
    C = 2  // Low value/frequency - counted least often
}
