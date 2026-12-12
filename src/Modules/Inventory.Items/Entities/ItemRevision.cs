namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a specific revision/version of an item.
/// Supports revision-controlled inventory where different revisions may have
/// different specifications, BOMs, or costs.
/// </summary>
public class ItemRevision : BaseEntity
{
    public Guid ItemId { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsDefault { get; set; } = true;
    public Guid? ClonedFromRevisionId { get; set; }
    public Guid? ReleasedBy { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public string? TransitionReason { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Revision identifier (e.g., "A", "B", "1.0", "2.1").</summary>
    public string RevisionCode { get; set; } = string.Empty;

    /// <summary>Description of changes in this revision.</summary>
    public string? ChangeDescription { get; set; }

    /// <summary>Revision status in the approval workflow.</summary>
    public RevisionStatus Status { get; set; } = RevisionStatus.Draft;

    /// <summary>Date this revision becomes effective.</summary>
    public DateTime? EffectiveDate { get; set; }

    /// <summary>Date this revision expires (if applicable).</summary>
    public DateTime? ExpirationDate { get; set; }

    /// <summary>Indicates if this is the currently active revision.</summary>
    public bool IsCurrent { get; set; }

    /// <summary>Approved by user ID.</summary>
    public Guid? ApprovedBy { get; set; }

    /// <summary>Date approved.</summary>
    public DateTime? ApprovedAt { get; set; }

    /// <summary>Revision notes.</summary>
    public string? Notes { get; set; }

    public int SortOrder { get; set; }

    // Navigation
    public virtual Item Item { get; set; } = null!;
}

public enum RevisionStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Released = 3,
    Obsolete = 4,
    Rejected = 5
}
