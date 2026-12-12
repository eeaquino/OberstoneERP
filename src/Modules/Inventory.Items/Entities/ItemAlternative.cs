namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines an alternative item that can be used as a substitute.
/// Supports both one-way and two-way substitution relationships.
/// </summary>
public class ItemAlternative : BaseEntity
{
    public Guid ItemId { get; set; }
    public Guid AlternativeItemId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Type of alternative relationship.</summary>
    public AlternativeType Type { get; set; } = AlternativeType.Substitute;

    /// <summary>Priority ranking (1 = first choice).</summary>
    public int Priority { get; set; } = 1;

    /// <summary>Conversion factor from original item to alternative.</summary>
    public decimal? ConversionFactor { get; set; }

    /// <summary>Effective start date.</summary>
    public DateTime? EffectiveFrom { get; set; }

    /// <summary>Effective end date.</summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Notes about this alternative relationship.</summary>
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Item Item { get; set; } = null!;
    public virtual Item AlternativeItem { get; set; } = null!;
}

public enum AlternativeType
{
    Substitute = 0,    // Can be used as a substitute
    Upgrade = 1,       // Higher-grade alternative
    Downgrade = 2,     // Lower-grade alternative
    Equivalent = 3,    // Functionally identical
    Supersedes = 4     // This item supersedes the original
}
