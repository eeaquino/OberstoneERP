namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// A shift definition within a manufacturing calendar (e.g., "Day Shift", "Night Shift").
/// </summary>
public class Shift : BaseEntity
{
    public Guid ManufacturingCalendarId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    /// <summary>
    /// Scheduled break duration within this shift (in minutes).
    /// </summary>
    public int BreakDurationMinutes { get; set; }

    /// <summary>
    /// Net available working minutes after breaks.
    /// Calculated: (EndTime - StartTime) - BreakDurationMinutes.
    /// </summary>
    public int NetWorkingMinutes { get; set; }

    /// <summary>
    /// Days of the week this shift applies (bitmask or comma-separated:
    /// 0=Sunday, 1=Monday, ... 6=Saturday).
    /// </summary>
    public string DaysOfWeek { get; set; } = "1,2,3,4,5";

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ManufacturingCalendar ManufacturingCalendar { get; set; } = null!;
}
