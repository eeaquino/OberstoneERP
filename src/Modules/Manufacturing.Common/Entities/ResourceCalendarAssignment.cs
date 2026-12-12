namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Assigns a manufacturing calendar to a resource, resource group, or work center.
/// </summary>
public class ResourceCalendarAssignment : BaseEntity
{
    public Guid ManufacturingCalendarId { get; set; }

    /// <summary>
    /// The type of entity this calendar is assigned to.
    /// </summary>
    public CalendarAssignmentTarget TargetType { get; set; }

    /// <summary>
    /// ID of the target entity (Resource, ResourceGroup, or WorkCenter).
    /// </summary>
    public Guid TargetId { get; set; }

    /// <summary>
    /// Date from which this calendar assignment is effective.
    /// </summary>
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>
    /// Optional end date for this calendar assignment.
    /// </summary>
    public DateOnly? EffectiveTo { get; set; }

    /// <summary>
    /// Priority when multiple calendars could apply (lower = higher priority).
    /// </summary>
    public int Priority { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ManufacturingCalendar ManufacturingCalendar { get; set; } = null!;
}

public enum CalendarAssignmentTarget
{
    Resource = 0,
    ResourceGroup = 1,
    WorkCenter = 2
}
