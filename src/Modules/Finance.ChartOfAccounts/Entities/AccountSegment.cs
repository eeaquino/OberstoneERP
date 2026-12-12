namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines the structure of an account number by segment.
/// For example, a chart of accounts may use segments like
/// "NaturalAccount.Department.Location" to form account 5000-01-NA.
/// </summary>
public class AccountSegment : BaseEntity
{
    /// <summary>
    /// Company this account segment definition belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Segment position in the account structure (1 = first segment).
    /// </summary>
    public int Position { get; set; }

    /// <summary>
    /// Name of the segment (e.g., "Natural Account", "Department", "Location").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Code for the segment (e.g., "ACCT", "DEPT", "LOC").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Length of the segment value (number of characters).
    /// </summary>
    public int Length { get; set; }

    /// <summary>
    /// Separator character used between segments (e.g., '-', '.').
    /// </summary>
    public string? Separator { get; set; }

    /// <summary>
    /// Financial dimension linked to this segment.
    /// </summary>
    public Guid? FinancialDimensionId { get; set; }

    /// <summary>
    /// Indicates whether this segment is required.
    /// </summary>
    public bool IsRequired { get; set; } = true;

    /// <summary>
    /// Indicates whether the segment is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual FinancialDimension? FinancialDimension { get; set; }
}