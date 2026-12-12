namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// A capability that pools interchangeable resources — even across different
/// resource groups — for scheduling. Resources are ordered by their
/// <see cref="ResourceCapability.Priority"/> so the scheduler picks the
/// best available one.
/// <para>
/// Example: "5-Axis Milling" capability may include a high-priority DMG Mori
/// from the "CNC" group and a lower-priority Haas from the "Milling" group.
/// </para>
/// </summary>
public class Capability : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Canonical catalog UOM identity; legacy text is a compatibility display copy.</summary>
    public Guid? UomId { get; set; }

    /// <summary>
    /// Unique capability code within the company.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Unit of measure for this capability (e.g., "KG" for weight capacity, "MM" for precision).
    /// </summary>
    public string? Uom { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ResourceCapability> ResourceCapabilities { get; set; } = [];
}
