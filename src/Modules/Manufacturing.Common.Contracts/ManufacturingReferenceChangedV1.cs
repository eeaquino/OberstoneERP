using Anoi.ModuleMessenger.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Common.Contracts;

/// <summary>Complete catalog snapshot; collections replace previous membership/default/calendar data. Tombstones retain versions.</summary>
[EventName("Erp.Manufacturing.Common.ManufacturingReferenceChanged.V1")]
public sealed record ManufacturingReferenceChangedV1 : IIntegrationEvent
{
    public required Guid EventId { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public required Guid TenantId { get; init; }
    public required Guid CompanyId { get; init; }
    public required Guid Id { get; init; }
    public required long Version { get; init; }
    public required string Kind { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required bool IsActive { get; init; }
    public bool IsDeleted { get; init; }
    public string? Description { get; init; }
    public bool AllowsParallelScheduling { get; init; } = true;
    public TimeOnly DefaultDayStartTime { get; init; } = new(8, 0);
    public TimeOnly DefaultDayEndTime { get; init; } = new(17, 0);
    public Guid? SiteId { get; init; }
    public Guid? PrimaryResourceGroupId { get; init; }
    public Guid? DefaultWorkCenterId { get; init; }
    public Guid? UomId { get; init; }
    public int? ResourceType { get; init; }
    public decimal DailyCapacity { get; init; }
    public decimal EfficiencyFactor { get; init; } = 1;
    public decimal UtilizationTarget { get; init; } = 1;
    public int ConcurrentOperations { get; init; } = 1;
    public decimal SetupTimeHours { get; init; }
    public decimal RunTimePerUnitHours { get; init; }
    public decimal FixedRunTimeHours { get; init; }
    public decimal QueueTimeHours { get; init; }
    public decimal WaitTimeHours { get; init; }
    public decimal MoveTimeHours { get; init; }
    public int MinimumCrewSize { get; init; } = 1;
    public string? WorkInstructions { get; init; }
    public IReadOnlyList<ResourceGroupMembershipV1> GroupMemberships { get; init; } = [];
    public IReadOnlyList<ResourceCapabilityAssignmentV1> Capabilities { get; init; } = [];
    public IReadOnlyList<CalendarShiftV1> Shifts { get; init; } = [];
    public IReadOnlyList<CalendarExceptionV1> Exceptions { get; init; } = [];
    public IReadOnlyList<CalendarAssignmentV1> CalendarAssignments { get; init; } = [];
}
public sealed record ResourceGroupMembershipV1(Guid Id, Guid ResourceGroupId, int Priority, bool IsPreferred);
public sealed record ResourceCapabilityAssignmentV1(Guid Id, Guid CapabilityId, int Priority, decimal? ProficiencyLevel, decimal? CapabilityValue);
public sealed record CalendarShiftV1(Guid Id, string Code, string Name, TimeOnly StartTime, TimeOnly EndTime, int BreakDurationMinutes, int NetWorkingMinutes, string DaysOfWeek, bool IsActive);
public sealed record CalendarExceptionV1(Guid Id, DateOnly ExceptionDate, int ExceptionType, decimal CapacityFactor, string? Description, TimeOnly? StartTime = null, TimeOnly? EndTime = null);
public sealed record CalendarAssignmentV1(Guid Id, int TargetType, Guid TargetId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, int Priority);
