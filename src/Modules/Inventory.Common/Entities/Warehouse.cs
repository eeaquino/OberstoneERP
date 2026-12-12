namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a physical warehouse within a site.
/// Supports multi-warehouse inventory management across sites and companies.
/// </summary>
public class Warehouse : BaseEntity
{
    /// <summary>Company this warehouse belongs to.</summary>
    public Guid CompanyId { get; set; }

    /// <summary>Site where the warehouse is physically located.</summary>
    public Guid SiteId { get; set; }

    /// <summary>Unique warehouse code within the company.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name of the warehouse.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description or notes about the warehouse.</summary>
    public string? Description { get; set; }

    /// <summary>Type of warehouse.</summary>
    public WarehouseType WarehouseType { get; set; } = WarehouseType.Standard;

    /// <summary>GL account for inventory in this warehouse (if overridden from item default).</summary>
    public Guid? InventoryAccountId { get; set; }

    /// <summary>Indicates if this warehouse allows negative inventory.</summary>
    public bool AllowNegativeInventory { get; set; }

    /// <summary>Indicates if this warehouse is a quarantine zone.</summary>
    public bool IsQuarantine { get; set; }

    /// <summary>Indicates if this warehouse requires put-away confirmation.</summary>
    public bool RequirePutaway { get; set; }

    /// <summary>Indicates if this warehouse requires pick confirmation.</summary>
    public bool RequirePickConfirmation { get; set; }

    /// <summary>Default put-away strategy for this warehouse.</summary>
    public PutawayStrategy DefaultPutawayStrategy { get; set; } = PutawayStrategy.None;

    /// <summary>Default pick strategy for this warehouse.</summary>
    public PickStrategy DefaultPickStrategy { get; set; } = PickStrategy.FIFO;

    /// <summary>Sort order for display.</summary>
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Site Site { get; set; } = null!;
    public virtual ICollection<StorageLocation> StorageLocations { get; set; } = [];
}

public enum WarehouseType
{
    Standard = 0,
    Receiving = 1,
    Shipping = 2,
    Quarantine = 3,
    Scrap = 4,
    Transit = 5,
    Consignment = 6,
    Subcontract = 7,
    Service = 8
}

public enum PutawayStrategy
{
    None = 0,
    FixedBin = 1,
    NearestBin = 2,
    RandomWithConfirmation = 3,
    BulkThenPick = 4,
    ZoneBased = 5
}

public enum PickStrategy
{
    FIFO = 0,
    LIFO = 1,
    FEFO = 2, // First Expired First Out
    BOMBased = 3,
    ZoneBased = 4,
    PickByLine = 5
}
