namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a resulting asset from an asset split operation.
/// </summary>
public class AssetSplitLine : BaseEntity
{
    public Guid AssetSplitId { get; set; }
    public Guid ResultingAssetId { get; set; }
    public decimal AllocatedCostPercent { get; set; }
    public decimal AllocatedCost { get; set; }
    public decimal AllocatedAccumulatedDepreciation { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual AssetSplit AssetSplit { get; set; } = null!;
    public virtual Asset ResultingAsset { get; set; } = null!;
}