namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a Construction-In-Progress (CIP) asset that is being built or assembled.
/// Costs are accumulated during construction and transferred to a fixed asset upon completion.
/// </summary>
public class CIPAsset : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public string CIPNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? AssetCategoryId { get; set; }
    public Guid? CostCenterId { get; set; }
    public string? Location { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? ExpectedCompletionDate { get; set; }
    public decimal TotalAccumulatedCost { get; set; }
    public decimal EstimatedTotalCost { get; set; }
    public decimal? EstimatedUsefulLifeMonths { get; set; }
    public Guid? EstimatedDepreciationMethodId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid CIPAccountId { get; set; }
    public CIPAssetStatus Status { get; set; } = CIPAssetStatus.InProgress;
    public DateTime? CapitalizedDate { get; set; }
    public Guid? ResultingAssetId { get; set; }
    public Guid? ProjectManagerId { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual AssetCategory? AssetCategory { get; set; }
    public virtual Account CIPAccount { get; set; } = null!;
    public virtual Asset? ResultingAsset { get; set; }
    public virtual ICollection<CIPCostEntry> CostEntries { get; set; } = [];
}

public enum CIPAssetStatus
{
    InProgress = 0,
    OnHold = 1,
    Completed = 2,
    Capitalized = 3,
    Cancelled = 4
}