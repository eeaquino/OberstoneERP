using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed partial class ManufacturingCatalogService
{
    private static void Batch<T>(IReadOnlyList<T> items, Func<T, Guid> id)
    {
        if (items.Count > 100) throw Invalid("Items", "CollectionTooLarge", "At most 100 children per catalog section are supported.");
        if (items.Where(x => id(x) != Guid.Empty).GroupBy(id).Any(x => x.Count() > 1)) throw Invalid("Items.Id", "DuplicateChildId", "Child IDs must be unique.");
    }
    private async Task<CatalogView> Mutate<T>(Guid id, HttpContext http, Func<T, CancellationToken, Task> mutation, CancellationToken ct) where T : BaseEntity
    {
        Api.RequirePermission(scope, WritePermission);
        return await store.WriteAsync(async token =>
        {
            var parent = await Get<T>(id, token);
            Api.RequireVersion(http, parent.Version);
            if (!Active(parent)) throw new ApiException(409, "InactiveParent", "Reactivate the catalog before maintaining children.");
            await RequireCompany(Values(parent).SiteId, token);
            await mutation(parent, token);
            Changed(parent); await store.SaveChangesAsync(token); await Publish(parent, token);
            return await View(parent, token);
        }, ct);
    }
    private void Reconcile<T, W>(List<T> existing, IReadOnlyList<W> writes, Func<W, Guid> getId, Action<T, W> apply) where T : BaseEntity, new()
    {
        Batch(writes, getId);
        var known = existing.ToDictionary(x => x.Id);
        foreach (var w in writes)
        {
            var id = getId(w);
            T child;
            if (id == Guid.Empty) { child = new(); New(child); store.Add(child); }
            else if (known.Remove(id, out var found)) { child = found; Changed(child); }
            else throw Invalid("Items.Id", "UnknownChild", "Nonempty child IDs must already belong to this parent. Omit ID to create.");
            apply(child, w);
        }
        foreach (var removed in known.Values) store.Remove(removed);
    }
    private static void StableChildKeys<T, W, K>(IReadOnlyList<T> existing, IReadOnlyList<W> writes, Func<T, Guid> oldId, Func<T, K> oldKey, Func<W, Guid> newId, Func<W, K> newKey) where K : notnull
    {
        var ids = existing.ToDictionary(oldId);
        var keys = existing.ToDictionary(oldKey);
        foreach (var w in writes)
        {
            if (newId(w) != Guid.Empty && ids.TryGetValue(newId(w), out var old) && !EqualityComparer<K>.Default.Equals(oldKey(old), newKey(w))) throw Invalid("Items", "ImmutableChildIdentity", "Child association/code/date identity is immutable. Remove it, then create a new child in a subsequent version.");
            if (newId(w) == Guid.Empty && keys.ContainsKey(newKey(w))) throw Invalid("Items.Id", "ExistingChildIdRequired", "Retain the existing child ID when maintaining the same association/code/date.");
        }
    }
    public Task<CatalogView> Memberships(Guid id, List<MembershipWrite> items, HttpContext http, CancellationToken ct) => Mutate<Resource>(id, http, async (r, token) =>
    {
        Batch(items, x => x.Id);
        if (items.GroupBy(x => x.ResourceGroupId).Any(x => x.Count() > 1) || items.Any(x => x.Priority < 0)) throw Invalid("Items", "InvalidMembership", "Groups must be unique; priority is nonnegative.");
        foreach (var w in items) await RequireGroup(w.ResourceGroupId, r.SiteId, token);
        var existing = await Children<ResourceGroupAssignment>().Where(x => x.ResourceId == id).ToListAsync(token);
        StableChildKeys(existing, items, x => x.Id, x => x.ResourceGroupId, x => x.Id, x => x.ResourceGroupId);
        Reconcile(existing, items, x => x.Id, (x, w) => { x.ResourceId = id; x.ResourceGroupId = w.ResourceGroupId; x.Priority = w.Priority; x.IsPreferred = w.IsPreferred; });
    }, ct);
    public Task<CatalogView> CapabilityAssignments(Guid id, List<CapabilityWrite> items, HttpContext http, CancellationToken ct) => Mutate<Resource>(id, http, async (r, token) =>
    {
        Batch(items, x => x.Id);
        if (items.GroupBy(x => x.CapabilityId).Any(x => x.Count() > 1) || items.Any(x => x.Priority < 0 || x.ProficiencyLevel < 0 || x.ProficiencyLevel > 1 || (x.ProficiencyLevel.HasValue && decimal.Round(x.ProficiencyLevel.Value, 3) != x.ProficiencyLevel) || x.CapabilityValue < 0 || x.CapabilityValue > 99999999999999.9999m || (x.CapabilityValue.HasValue && decimal.Round(x.CapabilityValue.Value, 4) != x.CapabilityValue))) throw Invalid("Items", "InvalidCapability", "Capabilities are unique; proficiency is 0–1, value and priority are nonnegative.");
        foreach (var w in items) if (!(await Get<Capability>(w.CapabilityId, token)).IsActive) throw Invalid("Items.CapabilityId", "InactiveCapability", "Capability must be active.");
        var existing = await Children<ResourceCapability>().Where(x => x.ResourceId == id).ToListAsync(token);
        StableChildKeys(existing, items, x => x.Id, x => x.CapabilityId, x => x.Id, x => x.CapabilityId);
        Reconcile(existing, items, x => x.Id, (x, w) => { x.ResourceId = id; x.CapabilityId = w.CapabilityId; x.Priority = w.Priority; x.ProficiencyLevel = w.ProficiencyLevel; x.CapabilityValue = w.CapabilityValue; });
    }, ct);
    public Task<CatalogView> Shifts(Guid id, List<ShiftWrite> items, HttpContext http, CancellationToken ct) => Mutate<ManufacturingCalendar>(id, http, async (r, token) =>
    {
        ValidateShifts(items);
        var existing = await Children<Shift>().Where(x => x.ManufacturingCalendarId == id).ToListAsync(token);
        StableChildKeys(existing, items, x => x.Id, x => x.Code, x => x.Id, x => x.Code);
        Reconcile(existing, items, x => x.Id, (x, w) => { x.ManufacturingCalendarId = id; x.Code = w.Code; x.Name = w.Name.Trim(); x.StartTime = w.StartTime; x.EndTime = w.EndTime; x.BreakDurationMinutes = w.BreakDurationMinutes; x.NetWorkingMinutes = DurationMinutes(w.StartTime, w.EndTime) - w.BreakDurationMinutes; x.DaysOfWeek = w.DaysOfWeek; x.IsActive = w.IsActive; });
    }, ct);
    public static int DurationMinutes(TimeOnly start, TimeOnly end) { var span = end.ToTimeSpan() - start.ToTimeSpan(); return (int)(span.TotalMinutes > 0 ? span.TotalMinutes : span.TotalMinutes + 1440); }
    public static void ValidateShifts(List<ShiftWrite> items)
    {
        Batch(items, x => x.Id);
        var occupied = new List<(int Start, int End)>();
        foreach (var w in items)
        {
            w.Code = Api.NormalizeCode(w.Code);
            if (string.IsNullOrWhiteSpace(w.Name) || w.Name.Trim().Length > 200 || w.StartTime == w.EndTime || w.StartTime.Ticks % TimeSpan.TicksPerMinute != 0 || w.EndTime.Ticks % TimeSpan.TicksPerMinute != 0 || w.BreakDurationMinutes < 0 || w.BreakDurationMinutes >= DurationMinutes(w.StartTime, w.EndTime)) throw Invalid("Items", "InvalidShift", "Shifts require a name, whole-minute unequal times, and breaks shorter than duration.");
            var days = (w.DaysOfWeek ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (days.Length == 0 || days.Any(x => !int.TryParse(x, out var d) || d < 0 || d > 6) || days.Distinct().Count() != days.Length) throw Invalid("Items.DaysOfWeek", "InvalidWeekDays", "Supply unique comma-separated day numbers 0–6.");
            var numbers = days.Select(int.Parse).Order().ToArray(); w.DaysOfWeek = string.Join(',', numbers);
            if (!w.IsActive) continue;
            foreach (var day in numbers)
            {
                int start = day * 1440 + (int)w.StartTime.ToTimeSpan().TotalMinutes; int end = start + DurationMinutes(w.StartTime, w.EndTime);
                var intervals = end <= 10080 ? new[] { (start, end) } : new[] { (start, 10080), (0, end - 10080) };
                foreach (var (a, b) in intervals) { if (occupied.Any(x => a < x.End && x.Start < b)) throw Invalid("Items", "OverlappingShifts", "Active shifts overlap, including overnight/week-boundary intervals."); occupied.Add((a, b)); }
            }
        }
        if (items.GroupBy(x => x.Code).Any(x => x.Count() > 1)) throw Invalid("Items.Code", "DuplicateShiftCode", "Shift codes must be unique within calendar.");
    }
    public Task<CatalogView> Exceptions(Guid id, List<ExceptionWrite> items, HttpContext http, CancellationToken ct) => Mutate<ManufacturingCalendar>(id, http, async (r, token) =>
    {
        Batch(items, x => x.Id);
        if (items.GroupBy(x => x.ExceptionDate).Any(x => x.Count() > 1)) throw Invalid("Items.ExceptionDate", "DuplicateException", "One exception is supported per calendar/business date.");
        foreach (var w in items)
        {
            if (!Enum.IsDefined((CalendarExceptionType)w.ExceptionType) || decimal.Round(w.CapacityFactor, 3) != w.CapacityFactor || w.CapacityFactor < 0 || w.CapacityFactor > 1 || w.Description?.Length > 500 || w.ExceptionDate == default) throw Invalid("Items", "InvalidCalendarException", "Invalid exception type, date, description or capacity factor.");
            if (w.StartTime.HasValue != w.EndTime.HasValue || (w.StartTime.HasValue && (w.StartTime == w.EndTime || w.StartTime.Value.Ticks % TimeSpan.TicksPerMinute != 0 || w.EndTime!.Value.Ticks % TimeSpan.TicksPerMinute != 0))) throw Invalid("Items", "InvalidExceptionTimes", "Provide both unequal whole-minute exception times, or neither.");
            if (w.ExceptionType == (int)CalendarExceptionType.PartialDay && !w.StartTime.HasValue) throw Invalid("Items", "PartialDayTimesRequired", "Partial-day exceptions require explicit times.");
            if (w.ExceptionType is (int)CalendarExceptionType.Holiday or (int)CalendarExceptionType.PlannedDowntime && w.CapacityFactor != 0) throw Invalid("Items.CapacityFactor", "NonzeroClosedDayCapacity", "Holidays/downtime must have zero capacity.");
        }
        var existing = await Children<CalendarException>().Where(x => x.ManufacturingCalendarId == id).ToListAsync(token);
        StableChildKeys(existing, items, x => x.Id, x => x.ExceptionDate, x => x.Id, x => x.ExceptionDate);
        Reconcile(existing, items, x => x.Id, (x, w) => { x.ManufacturingCalendarId = id; x.ExceptionDate = w.ExceptionDate; x.ExceptionType = (CalendarExceptionType)w.ExceptionType; x.CapacityFactor = w.CapacityFactor; x.Description = w.Description; x.StartTime = w.StartTime; x.EndTime = w.EndTime; });
    }, ct);
    private async Task RequireUnambiguousCalendar(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return;
        var own = await Children<ResourceCalendarAssignment>().Where(x => x.ManufacturingCalendarId == id).Take(101).ToListAsync(ct);
        if (own.Count > 100) throw Invalid("CalendarAssignments", "CollectionTooLarge", "Calendar exceeds supported assignment limit.");
        var otherIds = Scoped<ManufacturingCalendar>().Where(x => x.IsActive && x.Id != id).Select(x => x.Id);
        var other = Children<ResourceCalendarAssignment>().Where(x => otherIds.Contains(x.ManufacturingCalendarId));
        foreach (var w in own)
        {
            var end = w.EffectiveTo ?? DateOnly.MaxValue;
            if (await other.AnyAsync(x => x.TargetType == w.TargetType && x.TargetId == w.TargetId && x.Priority == w.Priority && x.EffectiveFrom < end && (x.EffectiveTo == null || w.EffectiveFrom < x.EffectiveTo), ct)) throw Invalid("IsActive", "AmbiguousCalendar", "Calendar cannot activate while equal-priority target assignments overlap another active calendar.");
        }
    }
    public Task<CatalogView> CalendarAssignments(Guid id, List<CalendarAssignmentWrite> items, HttpContext http, CancellationToken ct) => Mutate<ManufacturingCalendar>(id, http, async (r, token) =>
    {
        Batch(items, x => x.Id);
        foreach (var w in items)
        {
            if (!Enum.IsDefined((CalendarAssignmentTarget)w.TargetType) || w.TargetId == Guid.Empty || w.EffectiveFrom == default || w.EffectiveTo <= w.EffectiveFrom || w.Priority < 0) throw Invalid("Items", "InvalidCalendarAssignment", "Use a valid target, nonempty half-open dates and nonnegative priority.");
            bool active = (CalendarAssignmentTarget)w.TargetType switch { CalendarAssignmentTarget.Resource => (await Get<Resource>(w.TargetId, token)).IsActive, CalendarAssignmentTarget.ResourceGroup => (await Get<ResourceGroup>(w.TargetId, token)).IsActive, CalendarAssignmentTarget.WorkCenter => (await Get<WorkCenter>(w.TargetId, token)).IsActive, _ => false };
            if (!active) throw Invalid("Items.TargetId", "InactiveTarget", "Calendar targets must be active in this company.");
        }
        var otherCalendars = Scoped<ManufacturingCalendar>().Where(x => x.IsActive && x.Id != id).Select(x => x.Id);
        var other = Children<ResourceCalendarAssignment>().Where(x => otherCalendars.Contains(x.ManufacturingCalendarId));
        foreach (var w in items)
        {
            var end = w.EffectiveTo ?? DateOnly.MaxValue;
            if (items.Any(x => !ReferenceEquals(x, w) && x.TargetType == w.TargetType && x.TargetId == w.TargetId && x.Priority == w.Priority && x.EffectiveFrom < end && w.EffectiveFrom < (x.EffectiveTo ?? DateOnly.MaxValue)) || await other.AnyAsync(x => (int)x.TargetType == w.TargetType && x.TargetId == w.TargetId && x.Priority == w.Priority && x.EffectiveFrom < end && (x.EffectiveTo == null || w.EffectiveFrom < x.EffectiveTo), token)) throw Invalid("Items", "AmbiguousCalendar", "Equal-priority assignments for a target may not overlap, including other active calendars.");
        }
        var existing = await Children<ResourceCalendarAssignment>().Where(x => x.ManufacturingCalendarId == id).ToListAsync(token);
        Reconcile(existing, items, x => x.Id, (x, w) => { x.ManufacturingCalendarId = id; x.TargetType = (CalendarAssignmentTarget)w.TargetType; x.TargetId = w.TargetId; x.EffectiveFrom = w.EffectiveFrom; x.EffectiveTo = w.EffectiveTo; x.Priority = w.Priority; });
    }, ct);
}
