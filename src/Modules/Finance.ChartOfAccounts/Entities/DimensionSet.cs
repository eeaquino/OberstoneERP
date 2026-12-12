namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a set of dimension values linked to a journal entry line.
/// A dimension set groups multiple dimension entries together for reuse across lines.
/// </summary>
public class DimensionSet : BaseEntity
{
    /// <summary>
    /// Company this dimension set belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// User-friendly name for the dimension set.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Computed hash of dimension entries for deduplication.
    /// </summary>
    public string DimensionHash { get; set; } = string.Empty;

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<DimensionSetEntry> Entries { get; set; } = [];
    public virtual ICollection<JournalEntryLine> JournalEntryLines { get; set; } = [];
}