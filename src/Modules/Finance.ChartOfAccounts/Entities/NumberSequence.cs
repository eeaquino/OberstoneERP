namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines an auto-numbering sequence for document numbers.
/// Supports configurable prefix, suffix, and format patterns per company and document type.
/// </summary>
public class NumberSequence : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public NumberSequenceScope Scope { get; set; } = NumberSequenceScope.Company;
    public long NextNumber { get; set; } = 1;
    public long? MaximumNumber { get; set; }
    public string? Prefix { get; set; }
    public string? Suffix { get; set; }
    public int NumberLength { get; set; } = 8;
    public bool AllowManualAssignment { get; set; }
    public bool IsContinuous { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum NumberSequenceScope
{
    Tenant = 0,
    Company = 1,
    Site = 2
}