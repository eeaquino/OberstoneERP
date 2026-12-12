namespace OberstoneERP.Modules.Manufacturing.MRP.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Header for an MRP planning run — captures a snapshot of the planning process.
/// </summary>
public class MRPPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Type of MRP run: FullRegeneration, NetChange, Selective.
    /// </summary>
    public MRPRunType RunType { get; set; } = MRPRunType.FullRegeneration;

    /// <summary>
    /// Status: Draft, InProgress, Completed, Approved, Error.
    /// </summary>
    public MRPPlanStatus Status { get; set; } = MRPPlanStatus.Draft;

    /// <summary>
    /// Planning horizon start.
    /// </summary>
    public DateOnly HorizonStartDate { get; set; }

    /// <summary>
    /// Planning horizon end.
    /// </summary>
    public DateOnly HorizonEndDate { get; set; }

    /// <summary>
    /// Time bucket size used for this run (Days, Weeks, Months).
    /// </summary>
    public string TimeBucketSize { get; set; } = "Days";

    /// <summary>
    /// When the MRP run was started.
    /// </summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>
    /// When the MRP run completed.
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Who initiated the run.
    /// </summary>
    public Guid? InitiatedBy { get; set; }

    /// <summary>
    /// Whether to include firm planned orders.
    /// </summary>
    public bool IncludeFirmPlannedOrders { get; set; } = true;

    /// <summary>
    /// Whether to include safety stock in calculations.
    /// </summary>
    public bool IncludeSafetyStock { get; set; } = true;

    /// <summary>
    /// Whether to generate action messages for planners.
    /// </summary>
    public bool GenerateActionMessages { get; set; } = true;

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual ICollection<MRPPlanDetail> PlanDetails { get; set; } = [];
    public virtual ICollection<MRPActionMessage> ActionMessages { get; set; } = [];
}

public enum MRPRunType
{
    FullRegeneration = 0,
    NetChange = 1,
    Selective = 2
}

public enum MRPPlanStatus
{
    Draft = 0,
    InProgress = 1,
    Completed = 2,
    Approved = 3,
    Error = 4
}
