namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Links a document tag to a specific entity.
/// </summary>
public class DocumentTagAssignment : BaseEntity
{
    public Guid DocumentTagId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual DocumentTag DocumentTag { get; set; } = null!;
}