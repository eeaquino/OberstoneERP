namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a scheduled lease payment line in a lease amortization schedule under IFRS 16 / ASC 842.
/// </summary>
public class AssetLeaseScheduleLine : BaseEntity
{
    public Guid AssetLeaseId { get; set; }
    public int PeriodNumber { get; set; }
    public DateTime PaymentDate { get; set; }
    public decimal LeasePayment { get; set; }
    public decimal InterestExpense { get; set; }
    public decimal PrincipalReduction { get; set; }
    public decimal EndingLiability { get; set; }
    public decimal RouDepreciation { get; set; }
    public decimal EndingRouAsset { get; set; }
    public AssetLeaseScheduleLineStatus Status { get; set; } = AssetLeaseScheduleLineStatus.Pending;
    public DateTime? ActualPaymentDate { get; set; }
    public decimal? ActualPaymentAmount { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual AssetLease AssetLease { get; set; } = null!;
}

public enum AssetLeaseScheduleLineStatus
{
    Pending = 0,
    Posted = 1,
    Void = 2
}