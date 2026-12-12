namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a user-defined financial dimension for segment-level reporting.
/// Dimensions provide flexible analysis axes beyond the natural account structure,
/// such as Department, Region, Fund, Campaign, or Product Line.
/// </summary>
public class FinancialDimension : BaseEntity
{
    /// <summary>
    /// Company this dimension belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Unique code for the dimension (e.g., "DEPT", "REGION", "FUND").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Name of the dimension (e.g., "Department", "Region").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of the dimension and its purpose.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Indicates whether this dimension is required on all journal entry lines.
    /// </summary>
    public bool IsRequired { get; set; }

    /// <summary>
    /// Indicates whether this dimension allows free-text values
    /// or only values from the predefined list.
    /// </summary>
    public bool AllowFreeTextValues { get; set; }

    /// <summary>
    /// Indicates whether the dimension is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Sort order for display purposes.
    /// </summary>
    public int SortOrder { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<FinancialDimensionValue> Values { get; set; } = [];
    public virtual ICollection<DimensionSetEntry> DimensionSetEntries { get; set; } = [];
}