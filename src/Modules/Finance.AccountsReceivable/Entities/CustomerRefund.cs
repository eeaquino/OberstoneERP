namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Treasury.Entities;

/// <summary>
/// Represents a refund issued to a customer, typically due to overpayment
/// or credit note balance that the customer requested as cash back.
/// </summary>
public class CustomerRefund : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public string RefundNumber { get; set; } = string.Empty;
    public DateTime RefundDate { get; set; }
    public decimal RefundAmount { get; set; }
    public Guid CurrencyId { get; set; }
    public PaymentMethod RefundMethod { get; set; }
    public string? Reference { get; set; }
    public Guid? BankAccountId { get; set; }
    public string? CheckNumber { get; set; }
    public CustomerRefundStatus Status { get; set; } = CustomerRefundStatus.Draft;
    public Guid? JournalEntryId { get; set; }
    public Guid? CustomerPaymentId { get; set; }
    public Guid? CustomerCreditNoteId { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Customer Customer { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual BankAccount? BankAccount { get; set; }
    public virtual CustomerPayment? CustomerPayment { get; set; }
    public virtual CustomerCreditNote? CustomerCreditNote { get; set; }
}

public enum CustomerRefundStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Posted = 3,
    Void = 4
}