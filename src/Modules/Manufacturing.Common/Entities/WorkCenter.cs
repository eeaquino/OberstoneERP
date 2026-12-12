namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// A work center is a specific location on the production floor where
/// manufacturing operations are performed. It may contain one or more resources.
/// </summary>
public class WorkCenter : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Primary resource group assigned to this work center.
    /// </summary>
    public Guid? PrimaryResourceGroupId { get; set; }

    /// <summary>
    /// Physical location on the shop floor (e.g., "Building A, Bay 3").
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    /// Queue time before operations start (in hours).
    /// </summary>
    public decimal DefaultQueueTimeHours { get; set; }

    /// <summary>
    /// Wait time after operations complete (in hours).
    /// </summary>
    public decimal DefaultWaitTimeHours { get; set; }

    /// <summary>
    /// Move time to the next work center (in hours).
    /// </summary>
    public decimal DefaultMoveTimeHours { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual ResourceGroup? PrimaryResourceGroup { get; set; }
}
