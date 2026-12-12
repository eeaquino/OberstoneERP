namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an inventory item / SKU master record.
/// Items are the core entity for inventory management, supporting revision control,
/// multi-site/warehouse configuration, serial/lot tracking, and costing.
/// </summary>
public class Item : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? ProductFamilyId { get; set; }
    public PartSetupStatus SetupStatus { get; set; } = PartSetupStatus.Draft;
    public bool HasBeenActivated { get; set; }
    /// <summary>False for pre-existing legacy identities; their inventory-use state is unknown until the owner publishes evidence.</summary>
    public bool IsSetupManaged { get; set; }
    public Guid ItemGroupId { get; set; }

    /// <summary>Unique item number/code within the company.</summary>
    public string ItemNumber { get; set; } = string.Empty;

    /// <summary>Display name / short description.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Full description.</summary>
    public string? Description { get; set; }

    /// <summary>Search keywords for lookup.</summary>
    public string? SearchKeywords { get; set; }

    /// <summary>Type of item.</summary>
    public ItemType ItemType { get; set; } = ItemType.Purchased;

    /// <summary>Product type (Stock, Non-Stock, Service).</summary>
    public ItemProductType ProductType { get; set; } = ItemProductType.Stock;

    /// <summary>Base unit of measure for inventory quantities.</summary>
    public Guid BaseUomId { get; set; }

    /// <summary>Purchase unit of measure.</summary>
    public Guid? PurchaseUomId { get; set; }

    /// <summary>Sales unit of measure.</summary>
    public Guid? SalesUomId { get; set; }

    /// <summary>Production unit of measure.</summary>
    public Guid? ProductionUomId { get; set; }

    /// <summary>Net weight in kg.</summary>
    public decimal? NetWeight { get; set; }

    /// <summary>Gross weight in kg (including packaging).</summary>
    public decimal? GrossWeight { get; set; }

    /// <summary>Volume in cubic meters.</summary>
    public decimal? Volume { get; set; }

    /// <summary>Default costing method for this item.</summary>
    public CostingMethod CostingMethod { get; set; } = CostingMethod.AverageCosting;

    /// <summary>Standard cost (when using StandardCosting).</summary>
    public decimal? StandardCost { get; set; }

    /// <summary>Current unit cost (weighted average or last cost).</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Last purchase price.</summary>
    public decimal? LastPurchasePrice { get; set; }

    /// <summary>Default price / list price.</summary>
    public decimal? DefaultPrice { get; set; }

    /// <summary>Indicates serial number tracking.</summary>
    public SerialTrackingLevel SerialTracking { get; set; } = SerialTrackingLevel.None;

    /// <summary>Indicates lot/batch number tracking.</summary>
    public LotTrackingLevel LotTracking { get; set; } = LotTrackingLevel.None;

    /// <summary>Current active revision ID.</summary>
    public Guid? CurrentRevisionId { get; set; }

    /// <summary>Revision control mode.</summary>
    public RevisionControlMode RevisionControl { get; set; } = RevisionControlMode.None;

    /// <summary>Indicates if this item is shelf-life controlled (requires expiry dates).</summary>
    public bool IsShelfLifeControlled { get; set; }

    /// <summary>Shelf life in days.</summary>
    public int? ShelfLifeDays { get; set; }

    /// <summary>Minimum order quantity.</summary>
    public decimal? MinimumOrderQuantity { get; set; }

    /// <summary>Order multiple quantity.</summary>
    public decimal? OrderMultipleQuantity { get; set; }

    /// <summary>Lead time in days for procurement.</summary>
    public int? ProcurementLeadTimeDays { get; set; }

    /// <summary>Lead time in days for manufacturing.</summary>
    public int? ManufacturingLeadTimeDays { get; set; }

    /// <summary>Default GL inventory account.</summary>
    public Guid? InventoryAccountId { get; set; }

    /// <summary>Default GL COGS account.</summary>
    public Guid? CogsAccountId { get; set; }

    /// <summary>Default GL purchase accrual account.</summary>
    public Guid? PurchaseAccrualAccountId { get; set; }

    /// <summary>Default GL sales revenue account.</summary>
    public Guid? SalesRevenueAccountId { get; set; }

    /// <summary>Default GL inventory adjustment account.</summary>
    public Guid? InventoryAdjustmentAccountId { get; set; }

    /// <summary>Commodity code for customs/trade.</summary>
    public string? CommodityCode { get; set; }

    /// <summary>Country/region of origin.</summary>
    public string? CountryOfOrigin { get; set; }

    /// <summary>UN dangerous goods code.</summary>
    public string? DangerousGoodsCode { get; set; }

    /// <summary>Lifecycle status controlling purchasing, manufacturing, and sales behavior.</summary>
    public ItemLifecycleStatus LifecycleStatus { get; set; } = ItemLifecycleStatus.Active;

    /// <summary>Date the lifecycle status was changed.</summary>
    public DateTime? LifecycleStatusChangedAt { get; set; }

    /// <summary>Date when runout/discontinued becomes effective (for future-dated phase-outs).</summary>
    public DateTime? LifecycleEffectiveDate { get; set; }

    /// <summary>Reason for the lifecycle status change.</summary>
    public string? LifecycleChangeReason { get; set; }

    // Navigation
    public virtual ItemGroup ItemGroup { get; set; } = null!;
    public virtual ItemRevision? CurrentRevision { get; set; }
    public virtual ICollection<ItemRevision> Revisions { get; set; } = [];
    public virtual ICollection<ItemSite> ItemSites { get; set; } = [];
    public virtual ICollection<ItemBarcode> Barcodes { get; set; } = [];
}

public enum ItemType
{
    Purchased = 0,
    Manufactured = 1,
    Subcontract = 2,
    Phantom = 3,
    Service = 4,
    Expense = 5,
    Asset = 6,
    Packaging = 7,
    Consignment = 8
}

public enum ItemProductType
{
    Stock = 0,
    NonStock = 1,
    Service = 2
}

public enum SerialTrackingLevel
{
    None = 0,
    SerialAtReceipt = 1,
    SerialAtShipment = 2,
    SerialAtAllTransactions = 3
}

public enum LotTrackingLevel
{
    None = 0,
    LotAtReceipt = 1,
    LotAtAllTransactions = 2
}

public enum RevisionControlMode
{
    None = 0,
    RevisionOptional = 1,
    RevisionRequired = 2
}

/// <summary>
/// Controls the item's position in its product lifecycle.
/// Determines whether the item can be purchased, manufactured, or sold.
/// </summary>
public enum ItemLifecycleStatus
{
    /// <summary>Fully operational — purchasing, manufacturing, and sales are all allowed.</summary>
    Active = 0,

    /// <summary>
    /// Item is still active and sellable, but replenishment is blocked.
    /// No new purchase orders, manufacturing orders, or transfers in are allowed.
    /// Existing inventory is depleted through normal sales/consumption.
    /// </summary>
    Runout = 1,

    /// <summary>
    /// Item is being phased out. Purchasing/manufacturing may still occur but
    /// at reduced quantities. Sales continue normally.
    /// </summary>
    PhaseOut = 2,

    /// <summary>
    /// Fully discontinued. No purchasing, manufacturing, or sales allowed.
    /// Remaining inventory should be scrapped or written off.
    /// </summary>
    Discontinued = 3,

    /// <summary>Temporarily on hold — all transactions blocked pending review.</summary>
    OnHold = 4
}

public enum PartSetupStatus { Draft, Active, Inactive, Archived }
