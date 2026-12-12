namespace OberstoneERP.Modules.Finance.Intercompany.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines an elimination or adjustment rule for financial consolidation.
/// Each rule specifies how intercompany balances are eliminated or adjusted.
/// </summary>
public class ConsolidationRule : BaseEntity
{
    public Guid ConsolidationGroupId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ConsolidationRuleType RuleType { get; set; }
    public string? Description { get; set; }
    public string? AccountFilter { get; set; }
    public Guid? SourceCompanyId { get; set; }
    public Guid? TargetCompanyId { get; set; }
    public int Sequence { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ConsolidationGroup ConsolidationGroup { get; set; } = null!;
    public virtual Company? SourceCompany { get; set; }
    public virtual Company? TargetCompany { get; set; }
}

public enum ConsolidationRuleType
{
    IntercompanyElimination = 0,
    InvestmentElimination = 1,
    MinorityInterest = 2,
    Goodwill = 3,
    CurrencyTranslation = 4,
    FairValueAdjustment = 5,
    UniformAccountingPolicy = 6,
    Other = 99
}