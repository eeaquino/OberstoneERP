namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Treasury.Entities;

/// <summary>
/// Represents an employee expense claim for reimbursement of out-of-pocket expenses.
/// </summary>
public class ExpenseClaim : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid EmployeeVendorId { get; set; }
    public string ClaimNumber { get; set; } = string.Empty;
    public DateTime ClaimDate { get; set; }
    public DateTime? ExpenseStartDate { get; set; }
    public DateTime? ExpenseEndDate { get; set; }
    public string? Purpose { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1;
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ReimbursableAmount { get; set; }
    public decimal NonReimbursableAmount { get; set; }
    public decimal AdvanceAmount { get; set; }
    public decimal NetReimbursement => ReimbursableAmount - AdvanceAmount;
    public Guid? BankAccountId { get; set; }
    public ExpenseClaimStatus Status { get; set; } = ExpenseClaimStatus.Draft;
    public Guid? SubmittedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? JournalEntryId { get; set; }
    public Guid? VendorPaymentId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Vendor EmployeeVendor { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual BankAccount? BankAccount { get; set; }
    public virtual VendorPayment? VendorPayment { get; set; }
    public virtual ICollection<ExpenseClaimLine> Lines { get; set; } = [];
}

public enum ExpenseClaimStatus
{
    Draft = 0,
    Submitted = 1,
    UnderReview = 2,
    Approved = 3,
    Rejected = 4,
    Paid = 5,
    Void = 6
}