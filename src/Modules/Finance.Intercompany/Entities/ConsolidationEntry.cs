namespace OberstoneERP.Modules.Finance.Intercompany.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents an elimination or adjustment journal entry generated during consolidation.
/// </summary>
public class ConsolidationEntry : BaseEntity
{
    public Guid ConsolidationRunId { get; set; }
    public Guid? ConsolidationRuleId { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public string? Description { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public Guid SourceCompanyId { get; set; }
    public Guid TargetCompanyId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public ConsolidationEntryType EntryType { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ConsolidationRun ConsolidationRun { get; set; } = null!;
    public virtual ConsolidationRule? ConsolidationRule { get; set; }
    public virtual Company SourceCompany { get; set; } = null!;
    public virtual Company TargetCompany { get; set; } = null!;
}

public enum ConsolidationEntryType
{
    Elimination = 0,
    Adjustment = 1,
    MinorityInterest = 2,
    Goodwill = 3,
    Translation = 4
}