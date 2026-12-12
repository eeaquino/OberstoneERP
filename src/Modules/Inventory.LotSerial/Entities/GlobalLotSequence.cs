namespace OberstoneERP.Modules.Inventory.LotSerial.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Provides a single global sequence counter shared across all lot number templates.
/// When a template or item config uses <see cref="LotSequenceSource.Global"/>,
/// the next lot number pulls from this counter regardless of which template is used.
///
/// <para>
/// This allows different items to use different format templates (e.g., "LOT-{YYYY}{MM}{DD}-{SEQ}"
/// vs "BATCH-{ITEM}-{SEQ:6}") while still sharing a single consecutive sequence,
/// ensuring no gaps or duplicates across the entire company.
/// </para>
/// </summary>
public class GlobalLotSequence : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Unique code identifying this global sequence (e.g., "GLOBAL", "PHARMA-GLOBAL").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name for identification.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of this global sequence's purpose.</summary>
    public string? Description { get; set; }

    /// <summary>Current next sequence number to assign.</summary>
    public long NextSequenceNumber { get; set; } = 1;

    /// <summary>Number of digits for zero-padding the sequence.</summary>
    public int SequenceLength { get; set; } = 6;

    /// <summary>Maximum sequence number before blocking.</summary>
    public long? MaximumSequenceNumber { get; set; }

    /// <summary>If true, sequence gaps are not allowed.</summary>
    public bool IsContinuous { get; set; } = true;

    /// <summary>Date the sequence was last reset.</summary>
    public DateTime? LastResetDate { get; set; }

    /// <summary>Sequence number at time of last reset (for audit).</summary>
    public long? LastResetSequence { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<LotNumberTemplate> Templates { get; set; } = [];
    public virtual ICollection<ItemLotTemplate> ItemLotTemplates { get; set; } = [];
}
