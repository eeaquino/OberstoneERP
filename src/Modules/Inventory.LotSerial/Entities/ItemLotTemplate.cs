namespace OberstoneERP.Modules.Inventory.LotSerial.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Links an item to a lot number template, allowing per-item template configuration.
/// Items can share a company-level template or have their own dedicated template
/// with optional overrides for the sequence starting point and prefix/suffix.
/// </summary>
public class ItemLotTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid LotNumberTemplateId { get; set; }

    /// <summary>
    /// Override the starting sequence number for this item.
    /// If null, uses the template's NextSequenceNumber.
    /// Useful when migrating items with existing lot ranges to a new template.
    /// </summary>
    public long? OverrideNextSequence { get; set; }

    /// <summary>
    /// Override the template's prefix for this specific item.
    /// If null, uses the template's prefix (if any).
    /// </summary>
    public string? OverridePrefix { get; set; }

    /// <summary>
    /// Override the template's suffix for this specific item.
    /// If null, uses the template's suffix (if any).
    /// </summary>
    public string? OverrideSuffix { get; set; }

    /// <summary>
    /// Override the format pattern for this specific item.
    /// If null, uses the template's FormatPattern.
    /// Example: the company template is "LOT-{YYYY}{MM}{DD}-{SEQ}" but
    /// this item uses "RAW-{YYYY}{MM}{DD}-{SEQ}" instead.
    /// </summary>
    public string? OverrideFormatPattern { get; set; }

    /// <summary>
    /// Current sequence number for this item's lot generation.
    /// Used when SequenceSource is Item.
    /// </summary>
    public long CurrentSequence { get; set; } = 1;

    /// <summary>
    /// Source of the sequence counter for this item.
    /// Template = use the linked template's sequence source (template or global).
    /// Global   = pull from a shared GlobalLotSequence directly, bypassing the template.
    /// Item     = use this item's own CurrentSequence.
    /// </summary>
    public LotSequenceSource SequenceSource { get; set; } = LotSequenceSource.Template;

    /// <summary>Global sequence to pull from when SequenceSource is Global.</summary>
    public Guid? GlobalLotSequenceId { get; set; }

    /// <summary>Date the item's sequence was last reset.</summary>
    public DateTime? LastResetDate { get; set; }

    /// <summary>Indicates if manual lot numbers are allowed for this item.</summary>
    public bool? AllowManualAssignment { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual Item Item { get; set; } = null!;
    public virtual LotNumberTemplate LotNumberTemplate { get; set; } = null!;
    public virtual GlobalLotSequence? GlobalLotSequence { get; set; }
}
