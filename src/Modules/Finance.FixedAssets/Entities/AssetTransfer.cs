namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents the transfer of a fixed asset between locations,
/// cost centers, or companies.
/// </summary>
public class AssetTransfer : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid AssetId { get; set; }
    public string TransferNumber { get; set; } = string.Empty;
    public DateTime TransferDate { get; set; }
    public AssetTransferType TransferType { get; set; }
    public Guid? FromSiteId { get; set; }
    public Guid? ToSiteId { get; set; }
    public string? FromLocation { get; set; }
    public string? ToLocation { get; set; }
    public Guid? FromCostCenterId { get; set; }
    public Guid? ToCostCenterId { get; set; }
    public Guid? FromCompanyId { get; set; }
    public Guid? ToCompanyId { get; set; }
    public decimal BookValueAtTransfer { get; set; }
    public decimal AccumulatedDepreciationAtTransfer { get; set; }
    public AssetTransferStatus Status { get; set; } = AssetTransferStatus.Draft;
    public Guid? JournalEntryId { get; set; }
    public Guid? RequestedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset Asset { get; set; } = null!;
    public virtual Site? FromSite { get; set; }
    public virtual Site? ToSite { get; set; }
    public virtual Company? FromCompany { get; set; }
    public virtual Company? ToCompany { get; set; }
}

public enum AssetTransferType
{
    LocationChange = 0,
    CostCenterChange = 1,
    IntercompanyTransfer = 2,
    SiteTransfer = 3
}

public enum AssetTransferStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Completed = 3,
    Void = 4
}