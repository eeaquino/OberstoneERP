namespace OberstoneERP.Modules.Inventory.LotSerial.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Records a direct lot-to-lot transaction — the raw event where one or more
/// input (source) lots were consumed to produce an output (destination) lot.
///
/// <para>Examples:</para>
/// <list type="bullet">
///   <item>Production: Lot RAW-001 (steel coil) consumed to produce Lot FG-A (stamped part)</item>
///   <item>Lot Split: Lot BULK-100 split into Lot BULK-100A and Lot BULK-100B</item>
///   <item>Lot Merge: Lots SUB-A and SUB-B merged into Lot ASSY-001</item>
///   <item>Rework: Lot DEFECT-005 reworked into Lot DEFECT-005-R1</item>
/// </list>
///
/// <para>
/// Each LotTransaction triggers an update to the <see cref="LotTrace"/> closure table,
/// pre-computing all transitive ancestor/descendant relationships for fast any-depth queries.
/// </para>
/// </summary>
public class LotTransaction : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Auto-generated transaction number.</summary>
    public string TransactionNumber { get; set; } = string.Empty;

    /// <summary>Date and time of the transaction.</summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>Type of lot transaction.</summary>
    public LotTransactionType TransactionType { get; set; } = LotTransactionType.ProductionConsumption;

    // ── Source (what was consumed / input) ──

    /// <summary>The lot that was consumed as input.</summary>
    public Guid SourceLotId { get; set; }

    /// <summary>Denormalized: item of the source lot.</summary>
    public Guid SourceItemId { get; set; }

    /// <summary>Quantity consumed from the source lot.</summary>
    public decimal SourceQuantity { get; set; }

    /// <summary>Unit of measure for source quantity.</summary>
    public Guid SourceUomId { get; set; }

    /// <summary>Source quantity in base UOM.</summary>
    public decimal SourceQuantityBase { get; set; }

    // ── Destination (what was produced / output) ──

    /// <summary>The lot that was produced as output.</summary>
    public Guid DestinationLotId { get; set; }

    /// <summary>Denormalized: item of the destination lot.</summary>
    public Guid DestinationItemId { get; set; }

    /// <summary>Quantity produced in the destination lot.</summary>
    public decimal DestinationQuantity { get; set; }

    /// <summary>Unit of measure for destination quantity.</summary>
    public Guid DestinationUomId { get; set; }

    /// <summary>Destination quantity in base UOM.</summary>
    public decimal DestinationQuantityBase { get; set; }

    // ── Reference ──

    /// <summary>Production order / work order number.</summary>
    public string? ProductionOrderNumber { get; set; }

    /// <summary>Work center where the transaction occurred.</summary>
    public string? WorkCenterCode { get; set; }

    /// <summary>Operation/routing step number.</summary>
    public int? OperationNumber { get; set; }

    /// <summary>BOM revision reference.</summary>
    public string? BomRevision { get; set; }

    /// <summary>Source document reference.</summary>
    public string? Reference { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual LotNumber SourceLot { get; set; } = null!;
    public virtual LotNumber DestinationLot { get; set; } = null!;
}

public enum LotTransactionType
{
    /// <summary>Raw material / component consumed to produce a manufactured item.</summary>
    ProductionConsumption = 0,

    /// <summary>One lot split into multiple child lots.</summary>
    LotSplit = 1,

    /// <summary>Multiple lots merged into a single lot.</summary>
    LotMerge = 2,

    /// <summary>Lot transferred between warehouses/sites (same item).</summary>
    Transfer = 3,

    /// <summary>Defective lot reworked into a new lot.</summary>
    Rework = 4,

    /// <summary>Lot relabeled/renamed (same physical material).</summary>
    Relabel = 5,

    /// <summary>Returned goods re-entered as a new lot.</summary>
    ReturnReprocess = 6,

    /// <summary>By-product or co-product lot created during production.</summary>
    ByProduct = 7,

    /// <summary>Manual/adjustment trace link.</summary>
    Manual = 99
}
