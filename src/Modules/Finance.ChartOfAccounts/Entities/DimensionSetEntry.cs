namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a single dimension value assignment within a dimension set.
/// Maps a specific dimension value (e.g., "Sales") to a dimension type (e.g., "Department").
/// </summary>
public class DimensionSetEntry : BaseEntity
{
    /// <summary>
    /// Dimension set this entry belongs to.
    /// </summary>
    public Guid DimensionSetId { get; set; }

    /// <summary>
    /// Financial dimension this entry is for.
    /// </summary>
    public Guid FinancialDimensionId { get; set; }

    /// <summary>
    /// Selected dimension value. Null if a free-text value is used.
    /// </summary>
    public Guid? FinancialDimensionValueId { get; set; }

    /// <summary>
    /// Free-text value used when AllowFreeTextValues is true
    /// and no predefined value is selected.
    /// </summary>
    public string? FreeTextValue { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual DimensionSet DimensionSet { get; set; } = null!;
    public virtual FinancialDimension FinancialDimension { get; set; } = null!;
    public virtual FinancialDimensionValue? FinancialDimensionValue { get; set; }
}