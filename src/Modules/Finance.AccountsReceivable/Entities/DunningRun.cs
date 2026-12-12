namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a dunning run execution that processes overdue invoices
/// and generates dunning letters based on configured dunning levels.
/// </summary>
public class DunningRun : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RunNumber { get; set; } = string.Empty;
    public DateTime RunDate { get; set; }
    public DateTime? AsOfDate { get; set; }
    public string? CustomerFilter { get; set; }
    public int TotalCustomersProcessed { get; set; }
    public int TotalDunningLettersGenerated { get; set; }
    public decimal TotalOverdueAmount { get; set; }
    public decimal TotalDunningFees { get; set; }
    public DunningRunStatus Status { get; set; } = DunningRunStatus.Draft;
    public Guid? ExecutedBy { get; set; }
    public DateTime? ExecutedAt { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<DunningRunLine> Lines { get; set; } = [];
}

public enum DunningRunStatus
{
    Draft = 0,
    Simulated = 1,
    Executed = 2,
    Posted = 3,
    Cancelled = 4
}