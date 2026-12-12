namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Many-to-many assignment of resources to resource groups.
/// A resource can belong to multiple groups (e.g., a multi-purpose machine
/// in both "CNC" and "Milling" groups).
/// </summary>
public class ResourceGroupAssignment : BaseEntity
{
    public Guid ResourceId { get; set; }
    public Guid ResourceGroupId { get; set; }

    /// <summary>
    /// Priority of this resource within the group (lower = higher priority for scheduling).
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Whether this is the preferred resource within the group for scheduling.
    /// </summary>
    public bool IsPreferred { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Resource Resource { get; set; } = null!;
    public virtual ResourceGroup ResourceGroup { get; set; } = null!;
}
