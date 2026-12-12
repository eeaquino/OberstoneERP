namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a historical tax filing record submitted to a tax authority.
/// </summary>
public class TaxFiling : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid TaxReturnPeriodId { get; set; }
    public string FilingNumber { get; set; } = string.Empty;
    public DateTime FilingDate { get; set; }
    public DateTime? SubmittedDate { get; set; }
    public decimal TotalTaxableAmount { get; set; }
    public decimal TotalTaxAmount { get; set; }
    public decimal TaxPaidAmount { get; set; }
    public decimal? BalanceDue => TotalTaxAmount - TaxPaidAmount;
    public Guid CurrencyId { get; set; }
    public TaxFilingMethod FilingMethod { get; set; } = TaxFilingMethod.Electronic;
    public string? ConfirmationNumber { get; set; }
    public TaxFilingStatus Status { get; set; } = TaxFilingStatus.Draft;
    public Guid? PreparedBy { get; set; }
    public Guid? ReviewedBy { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual TaxReturnPeriod TaxReturnPeriod { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}

public enum TaxFilingMethod
{
    Electronic = 0,
    Paper = 1,
    Agent = 2
}

public enum TaxFilingStatus
{
    Draft = 0,
    Prepared = 1,
    Reviewed = 2,
    Submitted = 3,
    Accepted = 4,
    Rejected = 5,
    Amended = 6
}