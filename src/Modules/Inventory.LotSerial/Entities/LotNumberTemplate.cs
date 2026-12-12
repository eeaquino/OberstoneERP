namespace OberstoneERP.Modules.Inventory.LotSerial.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a reusable template for auto-generating lot numbers.
/// Templates use a format pattern with token placeholders that are resolved
/// at lot creation time (e.g., dates, sequences, item codes).
///
/// <para>Supported tokens:</para>
/// <list type="table">
///   <item><term>{YYYY}</term><description>4-digit year</description></item>
///   <item><term>{YY}</term><description>2-digit year</description></item>
///   <item><term>{MM}</term><description>2-digit month</description></item>
///   <item><term>{DD}</term><description>2-digit day</description></item>
///   <item><term>{DDD}</term><description>3-digit Julian day of year (001-366)</description></item>
///   <item><term>{WW}</term><description>2-digit ISO week number</description></item>
///   <item><term>{SEQ}</term><description>Auto-incrementing sequence, padded to SequenceLength</description></item>
///   <item><term>{ITEM}</term><description>Item number</description></item>
///   <item><term>{SUPPLIER}</term><description>Supplier lot number (if provided)</description></item>
///   <item><term>{SITE}</term><description>Site code</description></item>
///   <item><term>{WHSE}</term><description>Warehouse code</description></item>
/// </list>
///
/// <example>
/// "LOT-{YYYY}{MM}{DD}-{SEQ}" → "LOT-20260710-0001"
/// "BATCH-{ITEM}-{YY}{WW}-{SEQ}" → "BATCH-RAW001-2628-0042"
/// "PREFIX-{DDD}{YY}-{SEQ:6}" → "PREFIX-19226-000042"
/// </example>
/// </summary>
public class LotNumberTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Unique template code (e.g., "STANDARD", "FOOD-BATCH", "PHARMA").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of when this template should be used.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Format pattern with token placeholders.
    /// Example: "LOT-{YYYY}{MM}{DD}-{SEQ}" or "BATCH-{ITEM}-{SEQ:6}".
    /// The {SEQ} token supports an optional length override: {SEQ:8} uses 8 digits
    /// instead of the template-level SequenceLength.
    /// </summary>
    public string FormatPattern { get; set; } = "LOT-{YYYY}{MM}{DD}-{SEQ}";

    /// <summary>Next sequence number to assign (used when SequenceSource is Template).</summary>
    public long NextSequenceNumber { get; set; } = 1;

    /// <summary>Number of digits for the sequence (zero-padded). Default 4.</summary>
    public int SequenceLength { get; set; } = 4;

    /// <summary>Maximum sequence number before rolling over or blocking.</summary>
    public long? MaximumSequenceNumber { get; set; }

    /// <summary>
    /// Source of the sequence counter for this template.
    /// Template = uses this template's own NextSequenceNumber.
    /// Global   = pulls from a shared GlobalLotSequence (different templates, same counter).
    /// </summary>
    public LotSequenceSource SequenceSource { get; set; } = LotSequenceSource.Template;

    /// <summary>Global sequence to pull from when SequenceSource is Global.</summary>
    public Guid? GlobalLotSequenceId { get; set; }

    /// <summary>Static prefix (alternative to embedding in the pattern).</summary>
    public string? Prefix { get; set; }

    /// <summary>Static suffix (alternative to embedding in the pattern).</summary>
    public string? Suffix { get; set; }

    /// <summary>Scope of the template.</summary>
    public LotTemplateScope Scope { get; set; } = LotTemplateScope.Company;

    /// <summary>Indicates if manually entered lot numbers are allowed alongside auto-generated ones.</summary>
    public bool AllowManualAssignment { get; set; }

    /// <summary>If true, gaps in sequence are not allowed (e.g., for regulated industries).</summary>
    public bool IsContinuous { get; set; } = true;

    /// <summary>Indicates if the sequence resets daily (e.g., for date-prefixed lot numbers).</summary>
    public bool ResetDaily { get; set; }

    /// <summary>Indicates if the sequence resets monthly.</summary>
    public bool ResetMonthly { get; set; }

    /// <summary>Indicates if the sequence resets yearly.</summary>
    public bool ResetYearly { get; set; }

    /// <summary>Date the sequence was last reset.</summary>
    public DateTime? LastResetDate { get; set; }

    /// <summary>Sequence number at time of last reset (for audit).</summary>
    public long? LastResetSequence { get; set; }

    /// <summary>Notes about template usage.</summary>
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual GlobalLotSequence? GlobalLotSequence { get; set; }
    public virtual ICollection<ItemLotTemplate> ItemLotTemplates { get; set; } = [];
}

public enum LotTemplateScope
{
    /// <summary>Template is shared across all items in the company.</summary>
    Company = 0,

    /// <summary>Template is configured per item via ItemLotTemplate.</summary>
    PerItem = 1,

    /// <summary>Template is shared across a specific item group.</summary>
    ItemGroup = 2
}

/// <summary>
/// Determines where the sequence counter is sourced from when generating lot numbers.
/// </summary>
public enum LotSequenceSource
{
    /// <summary>Use the template's own NextSequenceNumber.</summary>
    Template = 0,

    /// <summary>Pull from a shared GlobalLotSequence — different templates share one counter.</summary>
    Global = 1,

    /// <summary>Use the item's own CurrentSequence (only valid on ItemLotTemplate).</summary>
    Item = 2
}
