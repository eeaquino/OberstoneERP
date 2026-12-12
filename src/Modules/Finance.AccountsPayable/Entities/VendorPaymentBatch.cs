namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Treasury.Entities;

/// <summary>
/// Represents a payment proposal/batch run that selects vendor invoices for payment
/// and generates the payment instructions (checks, ACH, wires).
/// </summary>
public class VendorPaymentBatch : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateTime PaymentDate { get; set; }
    public PaymentMethod DefaultPaymentMethod { get; set; } = PaymentMethod.Check;
    public Guid BankAccountId { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal TotalPaymentAmount { get; set; }
    public int VendorCount { get; set; }
    public int PaymentCount { get; set; }
    public DateTime? CutoffDate { get; set; }
    public VendorPaymentBatchStatus Status { get; set; } = VendorPaymentBatchStatus.Draft;
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BankAccount BankAccount { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual ICollection<VendorPayment> Payments { get; set; } = [];
}

public enum VendorPaymentBatchStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Posted = 3,
    Completed = 4,
    Void = 5
}