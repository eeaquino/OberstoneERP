namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a scheduled maintenance event for a fixed asset.
/// Tracks planned maintenance to support operational planning and budgeting.
/// </summary>
public class AssetMaintenanceSchedule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid AssetId { get; set; }
    public string ScheduleNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MaintenanceType MaintenanceType { get; set; }
    public string? Description { get; set; }
    public DateTime ScheduledDate { get; set; }
    public DateTime? NextScheduledDate { get; set; }
    public RecurrencePattern? RecurrencePattern { get; set; }
    public decimal? EstimatedCost { get; set; }
    public Guid CurrencyId { get; set; }
    public int? EstimatedDurationHours { get; set; }
    public string? ServiceProvider { get; set; }
    public AssetMaintenanceScheduleStatus Status { get; set; } = AssetMaintenanceScheduleStatus.Planned;
    public DateTime? CompletedDate { get; set; }
    public decimal? ActualCost { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Asset Asset { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}

public enum MaintenanceType
{
    Preventive = 0,
    Predictive = 1,
    Corrective = 2,
    ConditionBased = 3,
    Inspection = 4,
    Overhaul = 5,
    Calibration = 6
}

public enum RecurrencePattern
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3,
    Quarterly = 4,
    SemiAnnually = 5,
    Annually = 6,
    ByUsageUnits = 7
}

public enum AssetMaintenanceScheduleStatus
{
    Planned = 0,
    InProgress = 1,
    Completed = 2,
    Cancelled = 3,
    Overdue = 4
}