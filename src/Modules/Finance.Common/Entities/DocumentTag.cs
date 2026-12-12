namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a generic tag that can be applied to any entity for flexible categorization.
/// </summary>
public class DocumentTag : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Color { get; set; }
    public string? Description { get; set; }
    public TagScope Scope { get; set; } = TagScope.Global;
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<DocumentTagAssignment> Assignments { get; set; } = [];
}

public enum TagScope
{
    Global = 0,
    Personal = 1,
    System = 2
}