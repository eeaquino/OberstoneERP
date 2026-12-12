namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a long-term contract or pricing agreement with a vendor.
/// Tracks agreed-upon pricing, terms, and commitment amounts.
/// </summary>
public class VendorContract : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid VendorId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public VendorContractType ContractType { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public decimal? CommitmentAmount { get; set; }
    public decimal? MinimumOrderAmount { get; set; }
    public Guid CurrencyId { get; set; }
    public int? PaymentDays { get; set; }
    public Guid? PaymentTermsId { get; set; }
    public bool AutoRenew { get; set; }
    public int? NoticePeriodDays { get; set; }
    public VendorContractStatus Status { get; set; } = VendorContractStatus.Active;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Vendor Vendor { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual PaymentTerms? PaymentTerms { get; set; }
}

public enum VendorContractType
{
    FixedPrice = 0,
    CostPlus = 1,
    TimeAndMaterials = 2,
    VolumeBased = 3,
    Retainer = 4,
    Other = 99
}

public enum VendorContractStatus
{
    Draft = 0,
    Active = 1,
    Expired = 2,
    Terminated = 3,
    OnHold = 4
}