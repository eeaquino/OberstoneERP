namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Calendar exception for holidays, planned downtime, or extraordinary working days.
/// </summary>
public class CalendarException : BaseEntity
{
    public Guid ManufacturingCalendarId { get; set; }

    public DateOnly ExceptionDate { get; set; }

    /// <summary>
    /// Type of exception: Holiday, PlannedDowntime, ExtraWorkingDay, etc.
    /// </summary>
    public CalendarExceptionType ExceptionType { get; set; }

    /// <summary>
    /// If this is a partial-day exception, the start time for available hours.
    /// </summary>
    public TimeOnly? StartTime { get; set; }

    /// <summary>
    /// If this is a partial-day exception, the end time for available hours.
    /// </summary>
    public TimeOnly? EndTime { get; set; }

    public string? Description { get; set; }

    /// <summary>
    /// Overrides the standard capacity percentage (e.g., 0 for holidays, 0.5 for half-day).
    /// </summary>
    public decimal CapacityFactor { get; set; } = 0m;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ManufacturingCalendar ManufacturingCalendar { get; set; } = null!;
}

public enum CalendarExceptionType
{
    Holiday = 0,
    PlannedDowntime = 1,
    ExtraWorkingDay = 2,
    PartialDay = 3,
    Other = 99
}
