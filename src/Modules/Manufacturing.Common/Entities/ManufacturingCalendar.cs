namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a manufacturing calendar with working days, shifts, and exceptions (holidays, downtime).
/// Calendars are assigned to resources, resource groups, or work centers.
/// </summary>
public class ManufacturingCalendar : BaseEntity
{
    public Guid CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Default start time for a working day (e.g., "08:00").
    /// </summary>
    public TimeOnly DefaultDayStartTime { get; set; } = new(8, 0);

    /// <summary>
    /// Default end time for a working day (e.g., "17:00").
    /// </summary>
    public TimeOnly DefaultDayEndTime { get; set; } = new(17, 0);

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<Shift> Shifts { get; set; } = [];
    public virtual ICollection<CalendarException> CalendarExceptions { get; set; } = [];
    public virtual ICollection<ResourceCalendarAssignment> ResourceCalendarAssignments { get; set; } = [];
}
