namespace OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Capacity plan — defines available vs required capacity for resources over time buckets.
/// Supports Rough-Cut Capacity Planning (RCCP) and detailed Capacity Requirements Planning (CRP).
/// </summary>
public class CapacityPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// The resource or resource group this plan applies to.
    /// </summary>
    public Guid ResourceId { get; set; }

    /// <summary>
    /// Type of the capacity target.
    /// </summary>
    public CapacityTargetType TargetType { get; set; } = CapacityTargetType.Resource;

    /// <summary>
    /// Bucket start date/time.
    /// </summary>
    public DateTime BucketStart { get; set; }

    /// <summary>
    /// Bucket end date/time.
    /// </summary>
    public DateTime BucketEnd { get; set; }

    /// <summary>
    /// Total available capacity in this bucket (in hours).
    /// </summary>
    public decimal AvailableCapacityHours { get; set; }

    /// <summary>
    /// Total required/loaded capacity in this bucket (in hours).
    /// </summary>
    public decimal RequiredCapacityHours { get; set; }

    /// <summary>
    /// Available minus required (negative = overloaded).
    /// </summary>
    public decimal NetCapacityHours { get; set; }

    /// <summary>
    /// Capacity load as a percentage (Required / Available).
    /// </summary>
    public decimal LoadPercentage { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
}

public enum CapacityTargetType
{
    Resource = 0,
    ResourceGroup = 1,
    WorkCenter = 2
}
