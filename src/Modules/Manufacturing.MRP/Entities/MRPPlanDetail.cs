namespace OberstoneERP.Modules.Manufacturing.MRP.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Time-phased detail record for a single item within an MRP plan.
/// Captures gross requirements, scheduled receipts, planned orders, and projected balance.
/// </summary>
public class MRPPlanDetail : BaseEntity
{
    public Guid MRPPlanId { get; set; }

    /// <summary>
    /// The item this detail record applies to.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Time bucket date for this record.
    /// </summary>
    public DateOnly BucketDate { get; set; }

    /// <summary>
    /// Gross requirements (demand) in this bucket.
    /// </summary>
    public decimal GrossRequirements { get; set; }

    /// <summary>
    /// Scheduled receipts already in the pipeline.
    /// </summary>
    public decimal ScheduledReceipts { get; set; }

    /// <summary>
    /// Projected on-hand before planned orders.
    /// </summary>
    public decimal ProjectedOnHand { get; set; }

    /// <summary>
    /// Net requirements (shortfall after current inventory and scheduled receipts).
    /// </summary>
    public decimal NetRequirements { get; set; }

    /// <summary>
    /// Planned order receipt quantity.
    /// </summary>
    public decimal PlannedOrderReceipt { get; set; }

    /// <summary>
    /// Planned order release date (offset by lead time from receipt).
    /// </summary>
    public DateOnly PlannedOrderReleaseDate { get; set; }

    /// <summary>
    /// Planned order release quantity.
    /// </summary>
    public decimal PlannedOrderRelease { get; set; }

    /// <summary>
    /// Item's low-level code in the BOM structure.
    /// </summary>
    public int LowLevelCode { get; set; }

    /// <summary>
    /// Exception/action flags for this bucket (comma-separated codes).
    /// </summary>
    public string? ExceptionFlags { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual MRPPlan MRPPlan { get; set; } = null!;
}
