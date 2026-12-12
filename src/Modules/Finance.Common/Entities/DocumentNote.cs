namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a structured note attached to any entity.
/// Supports visibility control for internal vs. external notes.
/// </summary>
public class DocumentNote : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string NoteText { get; set; } = string.Empty;
    public NoteVisibility Visibility { get; set; } = NoteVisibility.Internal;
    public bool IsPinned { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum NoteVisibility
{
    Internal = 0,
    External = 1,
    Both = 2
}