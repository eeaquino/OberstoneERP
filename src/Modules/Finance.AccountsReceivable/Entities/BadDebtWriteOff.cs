namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Records the write-off of an uncollectible customer invoice.
/// Creates the appropriate bad debt expense and AR reduction entries.
/// </summary>
public class BadDebtWriteOff : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid CustomerInvoiceId { get; set; }
    public string WriteOffNumber { get; set; } = string.Empty;
    public DateTime WriteOffDate { get; set; }
    public decimal WriteOffAmount { get; set; }
    public Guid BadDebtExpenseAccountId { get; set; }
    public Guid? AllowanceAccountId { get; set; }
    public BadDebtWriteOffMethod Method { get; set; } = BadDebtWriteOffMethod.DirectWriteOff;
    public BadDebtWriteOffStatus Status { get; set; } = BadDebtWriteOffStatus.Draft;
    public Guid? JournalEntryId { get; set; }
    public Guid? RequestedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Customer Customer { get; set; } = null!;
    public virtual CustomerInvoice CustomerInvoice { get; set; } = null!;
    public virtual Account BadDebtExpenseAccount { get; set; } = null!;
    public virtual Account? AllowanceAccount { get; set; }
}

public enum BadDebtWriteOffMethod
{
    DirectWriteOff = 0,
    AllowanceMethod = 1
}

public enum BadDebtWriteOffStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Posted = 3,
    Recovered = 4,
    Void = 5
}