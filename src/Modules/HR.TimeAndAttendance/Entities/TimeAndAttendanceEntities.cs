namespace OberstoneERP.Modules.HR.TimeAndAttendance.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

public class TimeEntry : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime ClockIn { get; set; }
    public DateTime? ClockOut { get; set; }
    public decimal? HoursWorked { get; set; }
    public TimeEntryType EntryType { get; set; } = TimeEntryType.Regular;
    public Guid? CostCenterId { get; set; }
    public Guid? WorkOrderId { get; set; }
    public string? Notes { get; set; }
    public bool IsAdjusted { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class AttendanceRecord : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public DateTime? CheckInTime { get; set; }
    public DateTime? CheckOutTime { get; set; }
    public decimal? RegularHours { get; set; }
    public decimal? OvertimeHours { get; set; }
    public bool IsHoliday { get; set; }
    public bool IsWeekend { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class LeaveType : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal DefaultDaysPerYear { get; set; }
    public bool IsPaid { get; set; } = true;
    public bool RequiresApproval { get; set; } = true;
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<LeaveRequest> LeaveRequests { get; set; } = [];
}

public class LeaveRequest : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public LeaveRequestStatus Status { get; set; } = LeaveRequestStatus.Pending;
    public string? Reason { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual LeaveType LeaveType { get; set; } = null!;
}

public enum TimeEntryType
{
    Regular = 0,
    Overtime = 1,
    Holiday = 2,
    Weekend = 3,
    OnCall = 4
}

public enum AttendanceStatus
{
    Present = 0,
    Absent = 1,
    Late = 2,
    HalfDay = 3,
    OnLeave = 4,
    Holiday = 5
}

public enum LeaveRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3
}
