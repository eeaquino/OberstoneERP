namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a component of a fixed asset that is depreciated separately
/// per IFRS (IAS 16) and US GAAP component depreciation requirements.
/// E.g., an aircraft has airframe, engines, and landing gear as separate components.
/// </summary>
public class AssetComponent : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ParentAssetId { get; set; }
    public string ComponentNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal AcquisitionCost { get; set; }
    public decimal BookValue { get; set; }
    public decimal SalvageValue { get; set; }
    public decimal AccumulatedDepreciation { get; set; }
    public int UsefulLifeMonths { get; set; }
    public int RemainingLifeMonths { get; set; }
    public Guid DepreciationMethodId { get; set; }
    public decimal MonthlyDepreciation { get; set; }
    public AssetComponentStatus Status { get; set; } = AssetComponentStatus.Active;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset ParentAsset { get; set; } = null!;
    public virtual DepreciationMethod DepreciationMethod { get; set; } = null!;
    public virtual ICollection<AssetDepreciation> DepreciationHistory { get; set; } = [];
}

public enum AssetComponentStatus
{
    Active = 0,
    FullyDepreciated = 1,
    Replaced = 2,
    Disposed = 3
}