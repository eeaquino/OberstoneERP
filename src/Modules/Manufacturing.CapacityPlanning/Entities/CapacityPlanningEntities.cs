namespace OberstoneERP.Modules.Manufacturing.CapacityPlanning.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

public class WorkCenterCapacity : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WorkCenterId { get; set; }
    public DateTime EffectiveDate { get; set; }
    public decimal AvailableHoursPerDay { get; set; }
    public int AvailableDaysPerWeek { get; set; } = 5;
    public decimal EfficiencyFactor { get; set; } = 1.0m;
    public decimal UtilizationTarget { get; set; } = 0.85m;
    public int NumberOfMachines { get; set; } = 1;
    public int NumberOfOperators { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class CapacityLoad : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WorkCenterId { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public decimal AvailableHours { get; set; }
    public decimal PlannedHours { get; set; }
    public decimal ActualHours { get; set; }
    public decimal LoadPercentage { get; set; }
    public decimal OverloadHours { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class CapacityCalendar : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WorkCenterId { get; set; }
    public DateTime CalendarDate { get; set; }
    public CalendarDayType DayType { get; set; } = CalendarDayType.WorkingDay;
    public decimal WorkingHours { get; set; } = 8m;
    public TimeSpan StartTime { get; set; } = new(8, 0, 0);
    public TimeSpan EndTime { get; set; } = new(17, 0, 0);
    public string? Description { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum CalendarDayType { WorkingDay = 0, Weekend = 1, Holiday = 2, Maintenance = 3, Shutdown = 4 }
