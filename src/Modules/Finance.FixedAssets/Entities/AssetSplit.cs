namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Records the splitting of a single fixed asset into multiple separate assets.
/// Each resulting asset receives a proportional share of cost and accumulated depreciation.
/// </summary>
public class AssetSplit : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid SourceAssetId { get; set; }
    public string SplitNumber { get; set; } = string.Empty;
    public DateTime SplitDate { get; set; }
    public int NumberOfResultingAssets { get; set; }
    public decimal SourceAssetBookValue { get; set; }
    public decimal SourceAccumulatedDepreciation { get; set; }
    public AssetSplitStatus Status { get; set; } = AssetSplitStatus.Draft;
    public Guid? JournalEntryId { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset SourceAsset { get; set; } = null!;
    public virtual ICollection<AssetSplitLine> ResultingAssets { get; set; } = [];
}

public enum AssetSplitStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Completed = 3,
    Void = 4
}