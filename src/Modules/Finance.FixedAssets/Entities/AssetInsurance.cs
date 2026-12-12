namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Tracks insurance policies covering fixed assets.
/// </summary>
public class AssetInsurance : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? AssetId { get; set; }
    public Guid? AssetCategoryId { get; set; }
    public string PolicyNumber { get; set; } = string.Empty;
    public string InsuranceCompany { get; set; } = string.Empty;
    public string? AgentName { get; set; }
    public string? AgentContact { get; set; }
    public decimal CoverageAmount { get; set; }
    public decimal AnnualPremium { get; set; }
    public DateTime EffectiveDate { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public DateTime? RenewalDate { get; set; }
    public string? DeductibleDescription { get; set; }
    public AssetInsuranceStatus Status { get; set; } = AssetInsuranceStatus.Active;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset? Asset { get; set; }
    public virtual AssetCategory? AssetCategory { get; set; }
}

public enum AssetInsuranceStatus
{
    Active = 0,
    Expired = 1,
    Cancelled = 2,
    PendingRenewal = 3
}