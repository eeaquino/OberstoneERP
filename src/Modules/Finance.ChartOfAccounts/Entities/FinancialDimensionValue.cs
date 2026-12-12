namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a valid value for a financial dimension.
/// For example, dimension "Department" might have values "Sales", "Marketing", "Engineering".
/// </summary>
public class FinancialDimensionValue : BaseEntity
{
    /// <summary>
    /// Financial dimension this value belongs to.
    /// </summary>
    public Guid FinancialDimensionId { get; set; }

    /// <summary>
    /// Parent value ID for hierarchical structure within a dimension.
    /// </summary>
    public Guid? ParentValueId { get; set; }

    /// <summary>
    /// Unique code for the dimension value (e.g., "SALES", "NA-REGION").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Name of the dimension value (e.g., "Sales Department").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of the dimension value.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Hierarchical level within the dimension (0 = root).
    /// </summary>
    public int Level { get; set; }

    /// <summary>
    /// Full hierarchical path (e.g., "CORP.SALES.DIRECT").
    /// </summary>
    public string? HierarchyPath { get; set; }

    /// <summary>
    /// Indicates whether the value is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Sort order for display purposes.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// Date from which this value is valid.
    /// </summary>
    public DateTime? ValidFrom { get; set; }

    /// <summary>
    /// Date until which this value is valid.
    /// </summary>
    public DateTime? ValidTo { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual FinancialDimension FinancialDimension { get; set; } = null!;
    public virtual FinancialDimensionValue? ParentValue { get; set; }
    public virtual ICollection<FinancialDimensionValue> ChildValues { get; set; } = [];
    public virtual ICollection<DimensionSetEntry> DimensionSetEntries { get; set; } = [];
}