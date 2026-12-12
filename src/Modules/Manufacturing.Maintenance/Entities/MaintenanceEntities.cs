namespace OberstoneERP.Modules.Manufacturing.Maintenance.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

public class Equipment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? SerialNumber { get; set; }
    public Guid? WorkCenterId { get; set; }
    public EquipmentType EquipmentType { get; set; } = EquipmentType.Machine;
    public EquipmentStatus Status { get; set; } = EquipmentStatus.Active;
    public DateTime? InstallationDate { get; set; }
    public DateTime? WarrantyExpiry { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class MaintenancePlan : BaseEntity
{
    public Guid EquipmentId { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MaintenanceType MaintenanceType { get; set; } = MaintenanceType.Preventive;
    public int FrequencyDays { get; set; }
    public int? FrequencyMeterValue { get; set; }
    public string? MeterUnit { get; set; }
    public string? Instructions { get; set; }
    public decimal EstimatedHours { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Equipment Equipment { get; set; } = null!;
    public virtual ICollection<MaintenanceWorkOrder> WorkOrders { get; set; } = [];
}

public class MaintenanceWorkOrder : BaseEntity
{
    public Guid EquipmentId { get; set; }
    public Guid? MaintenancePlanId { get; set; }
    public Guid CompanyId { get; set; }
    public string WorkOrderNumber { get; set; } = string.Empty;
    public MaintenanceWOStatus Status { get; set; } = MaintenanceWOStatus.Open;
    public MaintenancePriority Priority { get; set; } = MaintenancePriority.Medium;
    public DateTime? ScheduledDate { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? CompletionDate { get; set; }
    public decimal ActualHours { get; set; }
    public decimal EstimatedCost { get; set; }
    public decimal ActualCost { get; set; }
    public string? Description { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Equipment Equipment { get; set; } = null!;
    public virtual MaintenancePlan? MaintenancePlan { get; set; }
}

public enum EquipmentType { Machine = 0, Tool = 1, Vehicle = 2, Facility = 3, Instrument = 4 }
public enum EquipmentStatus { Active = 0, UnderMaintenance = 1, Broken = 2, Retired = 3 }
public enum MaintenanceType { Preventive = 0, Predictive = 1, Corrective = 2, ConditionBased = 3 }
public enum MaintenanceWOStatus { Open = 0, InProgress = 1, Completed = 2, Closed = 3, Cancelled = 4 }
public enum MaintenancePriority { Low = 0, Medium = 1, High = 2, Emergency = 3 }
