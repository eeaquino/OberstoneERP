namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Many-to-many relationship between resources and their capabilities.
/// A capability can pool resources from entirely different resource groups,
/// enabling the scheduler to treat them as interchangeable alternatives.
/// </summary>
public class ResourceCapability : BaseEntity
{
    public Guid ResourceId { get; set; }
    public Guid CapabilityId { get; set; }

    /// <summary>
    /// Scheduling preference order within this capability.
    /// Lower numbers are preferred. The scheduler iterates resources in
    /// ascending priority order, selecting the first available one.
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Proficiency level or rating for this capability on this resource (0.0–1.0, or arbitrary scale).
    /// </summary>
    public decimal? ProficiencyLevel { get; set; }

    /// <summary>
    /// Optional value for the capability (e.g., 500 for "KG" weight capacity).
    /// </summary>
    public decimal? CapabilityValue { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Resource Resource { get; set; } = null!;
    public virtual Capability Capability { get; set; } = null!;
}
