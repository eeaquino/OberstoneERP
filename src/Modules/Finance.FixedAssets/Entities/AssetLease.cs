namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a lease agreement under IFRS 16 / ASC 842.
/// Tracks right-of-use (ROU) asset and lease liability for lessee accounting.
/// </summary>
public class AssetLease : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? VendorId { get; set; }
    public string LeaseNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public LeaseType LeaseType { get; set; }
    public LeaseClassification Classification { get; set; } = LeaseClassification.OperatingLease;
    public DateTime CommencementDate { get; set; }
    public DateTime EndDate { get; set; }
    public int LeaseTermMonths { get; set; }
    public decimal LeasePayments { get; set; }
    public PaymentFrequency PaymentFrequency { get; set; }
    public decimal? PaymentAmount { get; set; }
    public decimal? IncrementalBorrowingRate { get; set; }
    public decimal DiscountRate { get; set; }
    public decimal RightOfUseAsset { get; set; }
    public decimal LeaseLiability { get; set; }
    public decimal AccumulatedRouDepreciation { get; set; }
    public decimal RouBookValue => RightOfUseAsset - AccumulatedRouDepreciation;
    public Guid RouAssetAccountId { get; set; }
    public Guid LeaseLiabilityAccountId { get; set; }
    public Guid? RouDepreciationExpenseAccountId { get; set; }
    public Guid? InterestExpenseAccountId { get; set; }
    public Guid? RouAccumulatedDepreciationAccountId { get; set; }
    public Guid? RelatedAssetId { get; set; }
    public LeaseStatus Status { get; set; } = LeaseStatus.Active;
    public bool IsShortTermExemption { get; set; }
    public bool IsLowValueExemption { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Account RouAssetAccount { get; set; } = null!;
    public virtual Account LeaseLiabilityAccount { get; set; } = null!;
    public virtual Account? RouDepreciationExpenseAccount { get; set; }
    public virtual Account? InterestExpenseAccount { get; set; }
    public virtual Account? RouAccumulatedDepreciationAccount { get; set; }
    public virtual Asset? RelatedAsset { get; set; }
    public virtual ICollection<AssetLeaseScheduleLine> Schedule { get; set; } = [];
}

public enum LeaseClassification
{
    OperatingLease = 0,
    FinanceLease = 1
}

public enum LeaseType
{
    RealEstate = 0,
    Equipment = 1,
    Vehicle = 2,
    IT_Equipment = 3,
    Other = 99
}

public enum LeaseStatus
{
    Active = 0,
    Expired = 1,
    Terminated = 2,
    Modified = 3
}