namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Records the reconciliation of a vendor statement against our AP records.
/// Used to verify that our recorded payables match the vendor's records.
/// </summary>
public class VendorStatementReconciliation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid VendorId { get; set; }
    public string ReconciliationNumber { get; set; } = string.Empty;
    public DateTime StatementDate { get; set; }
    public DateTime? StatementReceivedDate { get; set; }
    public DateTime ReconciliationDate { get; set; }
    public decimal VendorStatementBalance { get; set; }
    public decimal OurAPBalance { get; set; }
    public decimal Difference { get; set; }
    public decimal InvoicesInTransit { get; set; }
    public decimal PaymentsInTransit { get; set; }
    public decimal Adjustments { get; set; }
    public decimal ReconciledBalance { get; set; }
    public Guid CurrencyId { get; set; }
    public VendorStatementReconciliationStatus Status { get; set; } = VendorStatementReconciliationStatus.Draft;
    public Guid? PerformedBy { get; set; }
    public Guid? ReviewedBy { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Vendor Vendor { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}

public enum VendorStatementReconciliationStatus
{
    Draft = 0,
    InProgress = 1,
    Balanced = 2,
    Reviewed = 3,
    Completed = 4
}