namespace OberstoneERP.Modules.HR.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a job title or position within the organization.
/// </summary>
public class JobTitle : BaseEntity
{
    /// <summary>
    /// Company this job title belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Unique code for the job title within the company.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name of the job title.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description of the role's responsibilities.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Standard grade or level band for this position (e.g., "L1", "M3", "Senior").
    /// </summary>
    public string? Grade { get; set; }

    /// <summary>
    /// Whether this job title is active for assignment.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Sort order for display purposes.
    /// </summary>
    public int SortOrder { get; set; }

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
