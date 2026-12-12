namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Records a fair value revaluation of a fixed asset (IFRS revaluation model).
/// Updates the asset's carrying value to fair value.
/// </summary>
public class AssetRevaluation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid AssetId { get; set; }
    public string RevaluationNumber { get; set; } = string.Empty;
    public DateTime RevaluationDate { get; set; }
    public decimal PreviousBookValue { get; set; }
    public decimal PreviousAccumulatedDepreciation { get; set; }
    public decimal NewFairValue { get; set; }
    public decimal RevaluationSurplus => NewFairValue - (PreviousBookValue - PreviousAccumulatedDepreciation);
    public Guid? RevaluationSurplusAccountId { get; set; }
    public Guid? RevaluationExpenseAccountId { get; set; }
    public AssetRevaluationStatus Status { get; set; } = AssetRevaluationStatus.Draft;
    public Guid? JournalEntryId { get; set; }
    public Guid? PerformedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ValuationMethod { get; set; }
    public string? ValuerName { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset Asset { get; set; } = null!;
    public virtual Account? RevaluationSurplusAccount { get; set; }
    public virtual Account? RevaluationExpenseAccount { get; set; }
}

public enum AssetRevaluationStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Posted = 3,
    Void = 4
}