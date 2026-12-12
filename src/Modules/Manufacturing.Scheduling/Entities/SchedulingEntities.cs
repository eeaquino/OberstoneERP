namespace OberstoneERP.Modules.Manufacturing.Scheduling.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

public class ProductionSchedule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ScheduleNumber { get; set; } = string.Empty;
    public DateTime ScheduleDate { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public ScheduleType ScheduleType { get; set; } = ScheduleType.Forward;
    public ScheduleStatus Status { get; set; } = ScheduleStatus.Draft;
    public string? Notes { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ScheduleLine> Lines { get; set; } = [];
}

public class ScheduleLine : BaseEntity
{
    public Guid ProductionScheduleId { get; set; }
    public Guid CompanyId { get; set; }
    public int Sequence { get; set; }
    public Guid WorkOrderId { get; set; }
    public Guid WorkCenterId { get; set; }
    public DateTime ScheduledStart { get; set; }
    public DateTime ScheduledEnd { get; set; }
    public decimal PlannedHours { get; set; }
    public ScheduleLineStatus Status { get; set; } = ScheduleLineStatus.Scheduled;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ProductionSchedule ProductionSchedule { get; set; } = null!;
}

public enum ScheduleType { Forward = 0, Backward = 1, Finite = 2, Infinite = 3 }
public enum ScheduleStatus { Draft = 0, Published = 1, InProgress = 2, Completed = 3 }
public enum ScheduleLineStatus { Scheduled = 0, Dispatched = 1, InProgress = 2, Completed = 3, Delayed = 4 }
