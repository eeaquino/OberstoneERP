namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// A logical grouping of similar resources for planning and scheduling purposes.
/// e.g., "CNC Machines", "Assembly Stations", "Paint Booth".
/// </summary>
public class ResourceGroup : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Canonical catalog UOM identity; legacy text is a compatibility display copy.</summary>
    public Guid? UomId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique group code within the company.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Default capacity UOM inherited by resources in this group.
    /// </summary>
    public string DefaultCapacityUom { get; set; } = "HOUR";

    /// <summary>
    /// Whether resources in this group can be scheduled in parallel.
    /// </summary>
    public bool AllowsParallelScheduling { get; set; } = true;

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual ICollection<Resource> Resources { get; set; } = [];
    public virtual ICollection<ResourceGroupAssignment> ResourceGroupAssignments { get; set; } = [];
}
