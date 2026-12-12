namespace OberstoneERP.Modules.Finance.Intercompany.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a group of companies for financial consolidation.
/// </summary>
public class ConsolidationGroup : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid ParentCompanyId { get; set; }
    public ConsolidationMethod ConsolidationMethod { get; set; } = ConsolidationMethod.Full;
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company ParentCompany { get; set; } = null!;
    public virtual ICollection<ConsolidationGroupCompany> Companies { get; set; } = [];
    public virtual ICollection<ConsolidationRule> Rules { get; set; } = [];
    public virtual ICollection<ConsolidationRun> Runs { get; set; } = [];
}

public enum ConsolidationMethod
{
    Full = 0,
    Proportional = 1,
    Equity = 2
}