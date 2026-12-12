namespace OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a template for recurring journal entries.
/// Supports automated posting of periodic entries such as depreciation, accruals, and prepayments.
/// </summary>
public class RecurringJournalTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public RecurringFrequency Frequency { get; set; } = RecurringFrequency.Monthly;
    public int DayOfMonth { get; set; } = 1;
    public int? DayOfWeek { get; set; }
    public DateTime FirstPostingDate { get; set; }
    public DateTime? LastPostingDate { get; set; }
    public int? OccurrenceCount { get; set; }
    public int OccurrencesPosted { get; set; }
    public DateTime? NextPostingDate { get; set; }
    public bool IsReversing { get; set; }
    public int? ReverseOnDay { get; set; }
    public Guid? DimensionSetId { get; set; }
    public RecurringJournalTemplateStatus Status { get; set; } = RecurringJournalTemplateStatus.Active;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual DimensionSet? DimensionSet { get; set; }
    public virtual ICollection<RecurringJournalTemplateLine> Lines { get; set; } = [];
}

public enum RecurringFrequency
{
    Daily = 0,
    Weekly = 1,
    BiWeekly = 2,
    Monthly = 3,
    Quarterly = 4,
    SemiAnnually = 5,
    Annually = 6
}

public enum RecurringJournalTemplateStatus
{
    Active = 0,
    Paused = 1,
    Completed = 2,
    Cancelled = 3
}