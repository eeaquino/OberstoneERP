namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a single line within a recurring journal template.
/// Each line has a fixed or formula-based debit/credit amount.
/// </summary>
public class RecurringJournalTemplateLine : BaseEntity
{
    public Guid RecurringJournalTemplateId { get; set; }
    public int LineNumber { get; set; }
    public Guid AccountId { get; set; }
    public string? Description { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public bool IsFormulaBased { get; set; }
    public string? DebitFormula { get; set; }
    public string? CreditFormula { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? ProfitCenterId { get; set; }
    public Guid? DimensionSetId { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual RecurringJournalTemplate RecurringJournalTemplate { get; set; } = null!;
    public virtual Account Account { get; set; } = null!;
}