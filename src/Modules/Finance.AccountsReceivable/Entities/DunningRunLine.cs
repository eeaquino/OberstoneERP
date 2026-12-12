namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a single customer's dunning result within a dunning run.
/// </summary>
public class DunningRunLine : BaseEntity
{
    public Guid DunningRunId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? CustomerInvoiceId { get; set; }
    public Guid DunningLevelId { get; set; }
    public int DaysOverdue { get; set; }
    public decimal OverdueAmount { get; set; }
    public decimal DunningFee { get; set; }
    public decimal InterestAmount { get; set; }
    public decimal TotalAmountDue { get; set; }
    public string? DunningLetterReference { get; set; }
    public DunningRunLineStatus Status { get; set; } = DunningRunLineStatus.Generated;
    public DateTime? SentDate { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual DunningRun DunningRun { get; set; } = null!;
    public virtual Customer Customer { get; set; } = null!;
    public virtual CustomerInvoice? CustomerInvoice { get; set; }
    public virtual DunningLevel DunningLevel { get; set; } = null!;
}

public enum DunningRunLineStatus
{
    Generated = 0,
    Sent = 1,
    Paid = 2,
    Disputed = 3,
    Cancelled = 4
}