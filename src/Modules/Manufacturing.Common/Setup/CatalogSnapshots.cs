using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed partial class ManufacturingCatalogService
{
    internal static CatalogWrite Values(BaseEntity e) => e switch
    {
        Resource r => new() { Code = r.Code, Name = r.Name, Description = r.Description, IsActive = r.IsActive, SiteId = r.SiteId, UomId = r.UomId, Resource = new((int)r.ResourceType, r.PrimaryResourceGroupId, r.DailyCapacity, r.EfficiencyFactor, r.UtilizationTarget, r.ConcurrentOperations) },
        ResourceGroup r => new() { Code = r.Code, Name = r.Name, Description = r.Description, IsActive = r.IsActive, SiteId = r.SiteId, UomId = r.UomId, ResourceGroup = new(r.AllowsParallelScheduling) },
        Capability r => new() { Code = r.Code, Name = r.Name, Description = r.Description, IsActive = r.IsActive, UomId = r.UomId },
        WorkCenter r => new() { Code = r.Code, Name = r.Name, Description = r.Description, IsActive = r.IsActive, SiteId = r.SiteId, WorkCenter = new(r.PrimaryResourceGroupId, r.Location, r.DefaultQueueTimeHours, r.DefaultWaitTimeHours, r.DefaultMoveTimeHours) },
        OperationMaster r => new() { Code = r.Code, Name = r.Name, Description = r.Description, IsActive = r.IsActive, SiteId = r.SiteId, UomId = r.UomId, OperationMaster = new(r.DefaultWorkCenterId, r.DefaultSetupTimeHours, r.DefaultRunTimePerUnitHours, r.DefaultFixedRunTimeHours, r.DefaultQueueTimeHours, r.DefaultWaitTimeHours, r.DefaultMoveTimeHours, r.DefaultMinimumCrewSize, r.DefaultWorkInstructions) },
        ManufacturingCalendar r => new() { Code = r.Code, Name = r.Name, Description = r.Description, IsActive = r.IsActive, Calendar = new(r.DefaultDayStartTime, r.DefaultDayEndTime) },
        _ => throw new InvalidOperationException("Unknown catalog.")
    };
    private async Task<CatalogView> View(BaseEntity e, CancellationToken ct)
    {
        var v = Values(e);
        List<ResourceGroupMembershipV1> groups = [];
        List<ResourceCapabilityAssignmentV1> caps = [];
        List<CalendarShiftV1> shifts = [];
        List<CalendarExceptionV1> exceptions = [];
        List<CalendarAssignmentV1> assignments = [];
        if (e is Resource)
        {
            groups = await Children<ResourceGroupAssignment>().Where(x => x.ResourceId == e.Id).OrderBy(x => x.Priority).ThenBy(x => x.Id).Take(101).Select(x => new ResourceGroupMembershipV1(x.Id, x.ResourceGroupId, x.Priority, x.IsPreferred)).ToListAsync(ct);
            caps = await Children<ResourceCapability>().Where(x => x.ResourceId == e.Id).OrderBy(x => x.Priority).ThenBy(x => x.Id).Take(101).Select(x => new ResourceCapabilityAssignmentV1(x.Id, x.CapabilityId, x.Priority, x.ProficiencyLevel, x.CapabilityValue)).ToListAsync(ct);
        }
        if (e is ManufacturingCalendar)
        {
            shifts = await Children<Shift>().Where(x => x.ManufacturingCalendarId == e.Id).OrderBy(x => x.Code).ThenBy(x => x.Id).Take(101).Select(x => new CalendarShiftV1(x.Id, x.Code, x.Name, x.StartTime, x.EndTime, x.BreakDurationMinutes, x.NetWorkingMinutes, x.DaysOfWeek, x.IsActive)).ToListAsync(ct);
            exceptions = await Children<CalendarException>().Where(x => x.ManufacturingCalendarId == e.Id).OrderBy(x => x.ExceptionDate).ThenBy(x => x.Id).Take(101).Select(x => new CalendarExceptionV1(x.Id, x.ExceptionDate, (int)x.ExceptionType, x.CapacityFactor, x.Description, x.StartTime, x.EndTime)).ToListAsync(ct);
            assignments = await Children<ResourceCalendarAssignment>().Where(x => x.ManufacturingCalendarId == e.Id).OrderBy(x => x.Priority).ThenBy(x => x.Id).Take(101).Select(x => new CalendarAssignmentV1(x.Id, (int)x.TargetType, x.TargetId, x.EffectiveFrom, x.EffectiveTo, x.Priority)).ToListAsync(ct);
        }
        if (groups.Count > 100 || caps.Count > 100 || shifts.Count > 100 || exceptions.Count > 100 || assignments.Count > 100) throw new ApiException(409, "LegacyCollectionTooLarge", "Legacy catalog exceeds the supported complete-snapshot limit; split the definition before publishing.");
        var evidence = new List<ReferenceEvidence>();
        foreach (var id in new Guid?[] { scope.CompanyId, v.SiteId }.Where(x => x.HasValue).Select(x => x!.Value))
        {
            var r = await store.Query<ManufacturingScopeReference>().SingleOrDefaultAsync(x => x.Id == id && x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId, ct);
            evidence.Add(new(id, id == scope.CompanyId ? "Company" : "Site", new(r is null ? "Unknown" : r.IsActive && !r.IsDeleted ? "Observed" : "Inactive", r?.Version ?? 0, r?.ObservedAt)));
        }
        if (v.UomId.HasValue)
        {
            var r = await store.Query<ManufacturingUomReference>().SingleOrDefaultAsync(x => x.Id == v.UomId && x.TenantId == scope.TenantId, ct);
            evidence.Add(new(v.UomId.Value, "Uom", new(r is null ? "Unknown" : r.IsActive && !r.IsDeleted ? "Observed" : "Inactive", r?.Version ?? 0, r?.ObservedAt)));
        }
        var kind = e switch { Resource => "Resource", ResourceGroup => "ResourceGroup", Capability => "Capability", WorkCenter => "WorkCenter", OperationMaster => "OperationMaster", ManufacturingCalendar => "Calendar", _ => throw new InvalidOperationException("Unknown catalog kind.") };
        return new(e.Id, kind, e.Version, v, groups, caps, shifts, exceptions, assignments, evidence, e.CreatedAt, e.CreatedBy, e.ModifiedAt, e.ModifiedBy);
    }
    internal async Task Publish(BaseEntity e, CancellationToken ct)
    {
        var view = await View(e, ct);
        var v = view.Values;
        var r = v.Resource; var o = v.OperationMaster; var w = v.WorkCenter;
        await store.PublishAsync(new ManufacturingReferenceChangedV1
        {
            EventId = Guid.CreateVersion7(), TenantId = e.TenantId, CompanyId = scope.CompanyId, Id = e.Id, Version = e.Version, Kind = view.Kind, Code = v.Code, Name = v.Name, Description = v.Description, IsActive = v.IsActive, IsDeleted = e.IsDeleted, SiteId = v.SiteId, UomId = v.UomId,
            PrimaryResourceGroupId = r?.PrimaryResourceGroupId ?? w?.PrimaryResourceGroupId,
            DefaultWorkCenterId = o?.DefaultWorkCenterId, ResourceType = r?.ResourceType, DailyCapacity = r?.DailyCapacity ?? 0, EfficiencyFactor = r?.EfficiencyFactor ?? 1, UtilizationTarget = r?.UtilizationTarget ?? 1, ConcurrentOperations = r?.ConcurrentOperations ?? 1,
            SetupTimeHours = o?.SetupTimeHours ?? 0, RunTimePerUnitHours = o?.RunTimePerUnitHours ?? 0, FixedRunTimeHours = o?.FixedRunTimeHours ?? 0, QueueTimeHours = o?.QueueTimeHours ?? w?.QueueTimeHours ?? 0, WaitTimeHours = o?.WaitTimeHours ?? w?.WaitTimeHours ?? 0, MoveTimeHours = o?.MoveTimeHours ?? w?.MoveTimeHours ?? 0, MinimumCrewSize = o?.MinimumCrewSize ?? 1, WorkInstructions = o?.WorkInstructions,
            AllowsParallelScheduling = v.ResourceGroup?.AllowsParallelScheduling ?? true, DefaultDayStartTime = v.Calendar?.DefaultDayStartTime ?? new(8, 0), DefaultDayEndTime = v.Calendar?.DefaultDayEndTime ?? new(17, 0),
            GroupMemberships = view.GroupMemberships, Capabilities = view.Capabilities, Shifts = view.Shifts, Exceptions = view.Exceptions, CalendarAssignments = view.CalendarAssignments
        }, ct);
    }
    /// <summary>Owner-controlled bounded export: clients invoke repeatedly per kind/page to bootstrap references. No source-version increment.</summary>
    public async Task<int> Export<T>(int page, int pageSize, CancellationToken ct) where T : BaseEntity
    {
        Api.RequirePermission(scope, "Manufacturing.Common.Export");
        return await store.WriteAsync(async token =>
        {
            var records = await OwnedIncludingDeleted<T>().OrderBy(x => EF.Property<string>(x, "Code")).ThenBy(x => x.Id).Skip(Api.PageOffset(page, pageSize)).Take(Api.PageSize(pageSize)).ToListAsync(token);
            foreach (var e in records) await Publish(e, token);
            return records.Count;
        }, ct);
    }
}
