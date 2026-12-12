namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Canonical operation master/template — defines the default parameters for a
/// named manufacturing operation (e.g., "GEL-CAST", "CNC-MILL", "ASM-MANUAL").
/// <para>
/// Routing operations reference an OperationMaster and copy its defaults,
/// then override any parameter needed for a specific item's Bill of Operations.
/// Work orders further copy from the routing and can override again for one-off
/// production runs (e.g., testing higher line speed).
/// </para>
/// </summary>
public class OperationMaster : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Canonical catalog UOM identity; legacy text is a compatibility display copy.</summary>
    public Guid? UomId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique operation code within the company (e.g., "GEL-CAST", "UV-CURE").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name (e.g., "Gel Casting Line", "CNC Mill Pocket").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    // ── Default timing parameters ──────────────────────────────────

    /// <summary>
    /// Default setup time (in hours).
    /// </summary>
    public decimal DefaultSetupTimeHours { get; set; }

    /// <summary>
    /// Default run time per unit (in hours). For a casting line that runs at
    /// 30 ft/min, this would be the hours per unit (e.g., per foot or per roll).
    /// </summary>
    public decimal DefaultRunTimePerUnitHours { get; set; }

    /// <summary>
    /// Default fixed run time independent of quantity (in hours).
    /// </summary>
    public decimal DefaultFixedRunTimeHours { get; set; }

    /// <summary>
    /// Default queue time before this operation (in hours).
    /// </summary>
    public decimal DefaultQueueTimeHours { get; set; }

    /// <summary>
    /// Default wait time after this operation (in hours).
    /// </summary>
    public decimal DefaultWaitTimeHours { get; set; }

    /// <summary>
    /// Default move time to the next operation (in hours).
    /// </summary>
    public decimal DefaultMoveTimeHours { get; set; }

    // ── Other defaults ─────────────────────────────────────────────

    /// <summary>
    /// Default minimum crew/labor size.
    /// </summary>
    public int DefaultMinimumCrewSize { get; set; } = 1;

    /// <summary>
    /// Default work instructions / standard operating procedure reference.
    /// </summary>
    public string? DefaultWorkInstructions { get; set; }

    /// <summary>
    /// Typical work center for this operation (can be overridden in the routing).
    /// </summary>
    public Guid? DefaultWorkCenterId { get; set; }

    /// <summary>
    /// Unit of measure for the run rate (e.g., "FT", "EA", "KG").
    /// </summary>
    public string? RunRateUom { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual WorkCenter? DefaultWorkCenter { get; set; }
}
