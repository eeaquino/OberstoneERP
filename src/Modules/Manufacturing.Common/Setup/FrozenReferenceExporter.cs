using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

/// <summary>Reads owner masters without publication or mutation. Coordinator supplies the tenant freeze.</summary>
public sealed class ManufacturingFrozenReferenceExporter(IModuleStore<ManufacturingCommonModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Manufacturing.Common";
    public IReadOnlyCollection<Type> ContractTypes { get; } = [typeof(ManufacturingReferenceChangedV1), typeof(ManufacturingCostRateChangedV1)];
    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct)
    {
        if (request.TenantId == Guid.Empty || request.Owner != Owner || request.ChunkSize is < 1 or > 100)
            throw new InvalidOperationException("Invalid frozen owner/tenant/chunk request.");
        ArgumentNullException.ThrowIfNull(writer);
        ct.ThrowIfCancellationRequested();
        await Catalog<ManufacturingCalendar>(request, writer, ct);
        await Catalog<WorkCenter>(request, writer, ct);
        await Catalog<ResourceGroup>(request, writer, ct);
        await Catalog<Resource>(request, writer, ct);
        await Catalog<Capability>(request, writer, ct);
        await Catalog<OperationMaster>(request, writer, ct);
        await Pages(store.Query<ManufacturingCostRate>().IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == request.TenantId), request.ChunkSize, async row =>
        {
            RequireKnown(row.Id, row.Version);
            var timestamp = (row.ModifiedAt == default ? row.CreatedAt : row.ModifiedAt).ToUniversalTime();
            await writer.WriteAsync(new ManufacturingCostRateChangedV1 { EventId = Guid.Empty, Timestamp = timestamp, TenantId = row.TenantId, CompanyId = row.CompanyId, Id = row.Id, Version = row.Version, TargetKind = row.TargetKind, TargetId = row.TargetId, RateKind = row.RateKind, CurrencyId = row.CurrencyId, AmountPerHour = row.AmountPerHour, EffectiveFrom = row.EffectiveFrom, EffectiveTo = row.EffectiveTo, Status = row.Status, IsActive = row.IsActive }, "ManufacturingCostRate/" + row.Id.ToString("N"), row.Version, ct);
        }, ct);
    }
    private Task Catalog<T>(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct) where T : BaseEntity =>
        Pages(store.Query<T>().IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == request.TenantId), request.ChunkSize, async row =>
        {
            RequireKnown(row.Id, row.Version);
            var values = ManufacturingCatalogService.Values(row);
            var r = values.Resource; var o = values.OperationMaster; var w = values.WorkCenter;
            var groups = row is Resource ? await Children<ResourceGroupAssignment>(request, x => x.ResourceId == row.Id, ct) : [];
            var caps = row is Resource ? await Children<ResourceCapability>(request, x => x.ResourceId == row.Id, ct) : [];
            var shifts = row is ManufacturingCalendar ? await Children<Shift>(request, x => x.ManufacturingCalendarId == row.Id, ct) : [];
            var exceptions = row is ManufacturingCalendar ? await Children<CalendarException>(request, x => x.ManufacturingCalendarId == row.Id, ct) : [];
            var assignments = row is ManufacturingCalendar ? await Children<ResourceCalendarAssignment>(request, x => x.ManufacturingCalendarId == row.Id, ct) : [];
            var company = row switch { Resource x => x.CompanyId, ResourceGroup x => x.CompanyId, Capability x => x.CompanyId, WorkCenter x => x.CompanyId, OperationMaster x => x.CompanyId, ManufacturingCalendar x => x.CompanyId, _ => throw new InvalidOperationException("Unknown manufacturing master.") };
            var audit = row.ModifiedAt ?? row.CreatedAt;
            var timestamp = new DateTimeOffset(audit.Kind == DateTimeKind.Local ? audit.ToUniversalTime() : DateTime.SpecifyKind(audit, DateTimeKind.Utc));
            var fact = new ManufacturingReferenceChangedV1
            {
                EventId = Guid.Empty, Timestamp = timestamp, TenantId = row.TenantId, CompanyId = company, Id = row.Id, Version = row.Version, Kind = ManufacturingCatalogService.Kind<T>(), Code = values.Code, Name = values.Name, Description = values.Description, IsActive = values.IsActive, IsDeleted = row.IsDeleted, SiteId = values.SiteId, UomId = values.UomId,
                PrimaryResourceGroupId = r?.PrimaryResourceGroupId ?? w?.PrimaryResourceGroupId, DefaultWorkCenterId = o?.DefaultWorkCenterId, ResourceType = r?.ResourceType, DailyCapacity = r?.DailyCapacity ?? 0, EfficiencyFactor = r?.EfficiencyFactor ?? 1, UtilizationTarget = r?.UtilizationTarget ?? 1, ConcurrentOperations = r?.ConcurrentOperations ?? 1,
                SetupTimeHours = o?.SetupTimeHours ?? 0, RunTimePerUnitHours = o?.RunTimePerUnitHours ?? 0, FixedRunTimeHours = o?.FixedRunTimeHours ?? 0, QueueTimeHours = o?.QueueTimeHours ?? w?.QueueTimeHours ?? 0, WaitTimeHours = o?.WaitTimeHours ?? w?.WaitTimeHours ?? 0, MoveTimeHours = o?.MoveTimeHours ?? w?.MoveTimeHours ?? 0, MinimumCrewSize = o?.MinimumCrewSize ?? 1, WorkInstructions = o?.WorkInstructions,
                AllowsParallelScheduling = values.ResourceGroup?.AllowsParallelScheduling ?? true, DefaultDayStartTime = values.Calendar?.DefaultDayStartTime ?? new(8, 0), DefaultDayEndTime = values.Calendar?.DefaultDayEndTime ?? new(17, 0),
                GroupMemberships = groups.OrderBy(x => x.Priority).ThenBy(x => x.Id).Select(x => new ResourceGroupMembershipV1(x.Id, x.ResourceGroupId, x.Priority, x.IsPreferred)).ToArray(),
                Capabilities = caps.OrderBy(x => x.Priority).ThenBy(x => x.Id).Select(x => new ResourceCapabilityAssignmentV1(x.Id, x.CapabilityId, x.Priority, x.ProficiencyLevel, x.CapabilityValue)).ToArray(),
                Shifts = shifts.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Id).Select(x => new CalendarShiftV1(x.Id, x.Code, x.Name, x.StartTime, x.EndTime, x.BreakDurationMinutes, x.NetWorkingMinutes, x.DaysOfWeek, x.IsActive)).ToArray(),
                Exceptions = exceptions.OrderBy(x => x.ExceptionDate).ThenBy(x => x.Id).Select(x => new CalendarExceptionV1(x.Id, x.ExceptionDate, (int)x.ExceptionType, x.CapacityFactor, x.Description, x.StartTime, x.EndTime)).ToArray(),
                CalendarAssignments = assignments.OrderBy(x => x.Priority).ThenBy(x => x.Id).Select(x => new CalendarAssignmentV1(x.Id, (int)x.TargetType, x.TargetId, x.EffectiveFrom, x.EffectiveTo, x.Priority)).ToArray()
            };
            await writer.WriteAsync(fact, typeof(T).Name + "/" + row.Id.ToString("N"), row.Version, ct);
        }, ct);
    private async Task<List<T>> Children<T>(FrozenExportRequest request, System.Linq.Expressions.Expression<Func<T, bool>> parent, CancellationToken ct) where T : BaseEntity
    {
        List<T> rows = [];
        await Pages(store.Query<T>().IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == request.TenantId && !x.IsDeleted).Where(parent), request.ChunkSize, x => { rows.Add(x); return Task.CompletedTask; }, ct);
        return rows;
    }
    private static async Task Pages<T>(IQueryable<T> source, int size, Func<T, Task> emit, CancellationToken ct) where T : class
    {
        Guid? last = null;
        while (true)
        {
            var query = source;
            if (last.HasValue) { var cursor = last.Value; query = query.Where(x => EF.Property<Guid>(x, "Id").CompareTo(cursor) > 0); }
            var rows = await query.OrderBy(x => EF.Property<Guid>(x, "Id")).Take(size).ToListAsync(ct);
            if (rows.Count == 0) return;
            foreach (var row in rows) { ct.ThrowIfCancellationRequested(); await emit(row); }
            last = (Guid)typeof(T).GetProperty("Id")!.GetValue(rows[^1])!;
        }
    }
    private static void RequireKnown(Guid id, long version)
    {
        if (id == Guid.Empty || version <= 0) throw new InvalidOperationException("Unknown authoritative source identity/version.");
    }
}
