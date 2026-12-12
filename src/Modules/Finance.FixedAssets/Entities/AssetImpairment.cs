namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Records an impairment write-down of a fixed asset when its recoverable amount
/// falls below its carrying value (IAS 36 / ASC 360).
/// </summary>
public class AssetImpairment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid AssetId { get; set; }
    public string ImpairmentNumber { get; set; } = string.Empty;
    public DateTime ImpairmentDate { get; set; }
    public decimal CarryingValueBefore { get; set; }
    public decimal RecoverableAmount { get; set; }
    public decimal ImpairmentLoss => CarryingValueBefore - RecoverableAmount;
    public decimal NewCarryingValue { get; set; }
    public Guid? ImpairmentLossAccountId { get; set; }
    public AssetImpairmentStatus Status { get; set; } = AssetImpairmentStatus.Draft;
    public Guid? JournalEntryId { get; set; }
    public Guid? PerformedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ImpairmentIndicator { get; set; }
    public string? FairValueLessCosts { get; set; }
    public string? ValueInUse { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset Asset { get; set; } = null!;
    public virtual Account? ImpairmentLossAccount { get; set; }
}

public enum AssetImpairmentStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Posted = 3,
    Reversed = 4,
    Void = 5
}