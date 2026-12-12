using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public class CatalogWrite
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid? SiteId { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? UomId { get; set; }
    public ResourceSettings? Resource { get; set; }
    public ResourceGroupSettings? ResourceGroup { get; set; }
    public WorkCenterSettings? WorkCenter { get; set; }
    public OperationSettings? OperationMaster { get; set; }
    public CalendarSettings? Calendar { get; set; }
}
public sealed record ResourceSettings(int ResourceType = 0, Guid? PrimaryResourceGroupId = null, decimal DailyCapacity = 0, decimal EfficiencyFactor = 1, decimal UtilizationTarget = 0.85m, int ConcurrentOperations = 1);
public sealed record ResourceGroupSettings(bool AllowsParallelScheduling = true);
public sealed record WorkCenterSettings(Guid? PrimaryResourceGroupId = null, string? Location = null, decimal QueueTimeHours = 0, decimal WaitTimeHours = 0, decimal MoveTimeHours = 0);
public sealed record OperationSettings(Guid? DefaultWorkCenterId = null, decimal SetupTimeHours = 0, decimal RunTimePerUnitHours = 0, decimal FixedRunTimeHours = 0, decimal QueueTimeHours = 0, decimal WaitTimeHours = 0, decimal MoveTimeHours = 0, int MinimumCrewSize = 1, string? WorkInstructions = null);
public sealed record CalendarSettings(TimeOnly DefaultDayStartTime, TimeOnly DefaultDayEndTime);
public sealed record CatalogView(Guid Id, string Kind, long Version, CatalogWrite Values, IReadOnlyList<ResourceGroupMembershipV1> GroupMemberships, IReadOnlyList<ResourceCapabilityAssignmentV1> Capabilities, IReadOnlyList<CalendarShiftV1> Shifts, IReadOnlyList<CalendarExceptionV1> Exceptions, IReadOnlyList<CalendarAssignmentV1> CalendarAssignments, IReadOnlyList<ReferenceEvidence> References, DateTime CreatedAt, Guid CreatedBy, DateTime? ModifiedAt, Guid? ModifiedBy);
public sealed record ReferenceEvidence(Guid Id, string Kind, ReferenceState State);
public sealed record CatalogOption(Guid Id, string Code, string Name, long Version, bool IsActive, Guid? SiteId, bool IsSelectable, string? Reason, Guid? UomId = null, IReadOnlyList<ReferenceEvidence>? References = null);
public class CatalogSearch
{
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public bool IncludeInactive { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? WorkCenterId { get; set; }
    public Guid? ResourceGroupId { get; set; }
    public Guid? CapabilityId { get; set; }
    public Guid? ResourceId { get; set; }
}
public sealed class CatalogHydrate { public Guid[] Ids { get; set; } = []; }
public sealed class MembershipWrite { public Guid Id { get; set; } public Guid ResourceGroupId { get; set; } public int Priority { get; set; } public bool IsPreferred { get; set; } }
public sealed class CapabilityWrite { public Guid Id { get; set; } public Guid CapabilityId { get; set; } public int Priority { get; set; } public decimal? ProficiencyLevel { get; set; } public decimal? CapabilityValue { get; set; } }
public sealed class ShiftWrite
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int BreakDurationMinutes { get; set; }
    public string DaysOfWeek { get; set; } = "1,2,3,4,5";
    public bool IsActive { get; set; } = true;
}
public sealed class ExceptionWrite
{
    public Guid Id { get; set; }
    public DateOnly ExceptionDate { get; set; }
    public int ExceptionType { get; set; }
    public decimal CapacityFactor { get; set; }
    public string? Description { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
}
public sealed class CalendarAssignmentWrite
{
    public Guid Id { get; set; }
    public int TargetType { get; set; }
    public Guid TargetId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int Priority { get; set; }
}
public sealed class MembershipsWrite { public List<MembershipWrite> Items { get; set; } = []; }
public sealed class CapabilitiesWrite { public List<CapabilityWrite> Items { get; set; } = []; }
public sealed class ShiftsWrite { public List<ShiftWrite> Items { get; set; } = []; }
public sealed class ExceptionsWrite { public List<ExceptionWrite> Items { get; set; } = []; }
public sealed class AssignmentsWrite { public List<CalendarAssignmentWrite> Items { get; set; } = []; }
