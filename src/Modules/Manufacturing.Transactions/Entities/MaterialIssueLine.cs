namespace OberstoneERP.Modules.Manufacturing.Transactions.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Line item within a material issue transaction.
/// </summary>
public class MaterialIssueLine : BaseEntity
{
    public Guid MaterialIssueId { get; set; }

    /// <summary>
    /// The work order component line being fulfilled.
    /// </summary>
    public Guid WorkOrderComponentId { get; set; }

    /// <summary>
    /// The item being issued.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Line number for display.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Quantity issued.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Unit of measure.
    /// </summary>
    public string Uom { get; set; } = "EA";

    /// <summary>
    /// Source location/bin the material was picked from.
    /// </summary>
    public string? FromLocation { get; set; }

    /// <summary>
    /// Destination location/bin on the shop floor.
    /// </summary>
    public string? ToLocation { get; set; }

    /// <summary>
    /// Lot number (if lot-tracked).
    /// </summary>
    public string? LotNumber { get; set; }

    /// <summary>
    /// Serial number (if serial-tracked).
    /// </summary>
    public string? SerialNumber { get; set; }

    /// <summary>
    /// Unit cost at time of issue (for costing).
    /// </summary>
    public decimal UnitCost { get; set; }

    /// <summary>
    /// Extended cost = Quantity * UnitCost.
    /// </summary>
    public decimal ExtendedCost { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual MaterialIssue MaterialIssue { get; set; } = null!;
}
