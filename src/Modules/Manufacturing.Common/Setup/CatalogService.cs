using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed partial class ManufacturingCatalogService(IModuleStore<ManufacturingCommonModule> store, IRequestScope scope)
{
    public const string ReadPermission = "Manufacturing.Common.Read";
    public const string WritePermission = "Manufacturing.Common.Maintain";
    public const string DeactivatePermission = "Manufacturing.Common.Deactivate";
    public const string ActivatePermission = "Manufacturing.Common.Activate";
    internal IQueryable<T> OwnedIncludingDeleted<T>() where T : BaseEntity => store.Query<T>().IgnoreQueryFilters().Where(x => x.TenantId == scope.TenantId && EF.Property<Guid>(x, "CompanyId") == scope.CompanyId);
    internal IQueryable<T> Scoped<T>() where T : BaseEntity => OwnedIncludingDeleted<T>().Where(x => !x.IsDeleted);
    internal IQueryable<T> Children<T>() where T : BaseEntity => store.Query<T>().Where(x => x.TenantId == scope.TenantId && !x.IsDeleted);
    internal async Task<T> Get<T>(Guid id, CancellationToken ct) where T : BaseEntity => await Scoped<T>().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApiException(404, "not_found", "Catalog entry was not found in this scope.");
    internal static ApiException Invalid(string field, string code, string message) => new(422, code, message, field);
    internal void New(BaseEntity e) { e.Id = Guid.CreateVersion7(); e.TenantId = scope.TenantId; e.CreatedAt = DateTime.UtcNow; e.CreatedBy = scope.UserId; e.Version = 1; }
    internal void Changed(BaseEntity e) { if (e.Version <= 0 || e.Version == long.MaxValue) throw new ApiException(409, "InvalidVersion", "The aggregate version cannot be advanced."); e.Version++; e.ModifiedAt = DateTime.UtcNow; e.ModifiedBy = scope.UserId; }
    public static string Kind<T>() => typeof(T) == typeof(ManufacturingCalendar) ? "Calendar" : typeof(T).Name;
    private static bool HasSite<T>() => typeof(T) == typeof(Resource) || typeof(T) == typeof(ResourceGroup) || typeof(T) == typeof(WorkCenter) || typeof(T) == typeof(OperationMaster);
    private async Task RequireCompany(Guid? siteId, CancellationToken ct)
    {
        var q = store.Query<ManufacturingScopeReference>().Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId && x.IsActive && !x.IsDeleted);
        if (!await q.AnyAsync(x => x.Id == scope.CompanyId && x.Kind == "Company", ct)) throw Invalid("Company", "ReferenceNotReady", "Active company evidence has not been observed.");
        if (siteId.HasValue && !await q.AnyAsync(x => x.Id == siteId && x.Kind == "Site", ct)) throw Invalid("SiteId", "ReferenceNotReady", "Site is unknown, inactive or outside the company.");
    }
    private async Task<string?> RequireUom(Guid? id, bool required, CancellationToken ct)
    {
        if (id is null) { if (required) throw Invalid("UomId", "UomRequired", "A canonical UOM ID is required."); return null; }
        var r = await store.Query<ManufacturingUomReference>().SingleOrDefaultAsync(x => x.Id == id && x.TenantId == scope.TenantId && x.CompanyId == Guid.Empty && x.IsActive && !x.IsDeleted, ct);
        if (r is null) throw Invalid("UomId", "ReferenceNotReady", "Active tenant-global UOM evidence is required.");
        if (r.Code.Length > 20) throw Invalid("UomId", "UnsupportedUomCode", "The authoritative UOM code exceeds legacy catalog display precision (20 characters).");
        return r.Code;
    }
    internal async Task<ResourceGroup> RequireGroup(Guid id, Guid? siteId, CancellationToken ct)
    {
        var r = await Get<ResourceGroup>(id, ct);
        if (!r.IsActive || (r.SiteId.HasValue && r.SiteId != siteId)) throw Invalid("ResourceGroupId", "IncompatibleResourceGroup", "Resource group is inactive or belongs to a different site.");
        return r;
    }
    public async Task<CatalogView> Save<T>(Guid? id, CatalogWrite w, HttpContext http, CancellationToken ct) where T : BaseEntity, new()
    {
        Api.RequirePermission(scope, WritePermission);
        return await store.WriteAsync(async token =>
        {
            var e = id.HasValue ? await Get<T>(id.Value, token) : new T();
            if (id.HasValue) Api.RequireVersion(http, e.Version);
            if (id.HasValue && Active(e) != w.IsActive) Api.RequirePermission(scope, w.IsActive ? ActivatePermission : DeactivatePermission);
            if (id.HasValue && HasSite<T>() && Values(e).SiteId != w.SiteId) throw new ApiException(409, "ImmutableCatalogSite", "Create a new catalog identity instead of moving a referenced master between sites.", "SiteId");
            await Apply(e, w, token);
            if (e is ManufacturingCalendar calendar && calendar.IsActive) await RequireUnambiguousCalendar(calendar.Id, token);
            if (await OwnedIncludingDeleted<T>().AnyAsync(x => x.Id != e.Id && EF.Property<string>(x, "Code").Trim().ToUpper() == w.Code, token)) throw new ApiException(409, "DuplicateCode", "Code is already reserved in this company.", "Code");
            if (id.HasValue) Changed(e); else { New(e); store.Add(e); }
            await store.SaveChangesAsync(token);
            await Publish(e, token);
            return await View(e, token);
        }, ct);
    }
    private async Task Apply<T>(T e, CatalogWrite w, CancellationToken ct) where T : BaseEntity
    {
        w.Code = Api.NormalizeCode(w.Code);
        w.Name = w.Name?.Trim() ?? "";
        if (w.Name.Length is < 1 or > 200) throw Invalid("Name", "InvalidName", "Name requires 1–200 characters.");
        if (w.Description?.Length > 500) throw Invalid("Description", "TooLong", "Description has maximum 500 characters.");
        if (!HasSite<T>() && w.SiteId != null) throw Invalid("SiteId", "UnsupportedField", "This catalog is company-wide.");
        var kind = Kind<T>();
        if ((w.Resource != null && kind != "Resource") || (w.ResourceGroup != null && kind != "ResourceGroup") || (w.WorkCenter != null && kind != "WorkCenter") || (w.OperationMaster != null && kind != "OperationMaster") || (w.Calendar != null && kind != "Calendar")) throw Invalid("Values", "UnsupportedField", "Settings must match the owning catalog kind.");
        if (kind is "WorkCenter" or "Calendar" && w.UomId != null) throw Invalid("UomId", "UnsupportedField", "This catalog has no UOM.");
        await RequireCompany(w.SiteId, ct);
        var uom = await RequireUom(w.UomId, kind is "Resource" or "ResourceGroup", ct);
        switch (e)
        {
            case Resource r:
                var rs = w.Resource ?? throw Invalid("Resource", "SettingsRequired", "Resource settings are required.");
                if (!Enum.IsDefined((ResourceType)rs.ResourceType) || rs.DailyCapacity < 0 || rs.DailyCapacity > 99999999999999.9999m || decimal.Round(rs.DailyCapacity, 4) != rs.DailyCapacity || decimal.Round(rs.EfficiencyFactor, 3) != rs.EfficiencyFactor || decimal.Round(rs.UtilizationTarget, 3) != rs.UtilizationTarget || rs.EfficiencyFactor <= 0 || rs.EfficiencyFactor > 9.999m || rs.UtilizationTarget < 0 || rs.UtilizationTarget > 1 || rs.ConcurrentOperations is < 1 or > 1000) throw Invalid("Resource", "InvalidCapacity", "Invalid resource type, capacity, efficiency, utilization or concurrency.");
                if (rs.PrimaryResourceGroupId.HasValue) await RequireGroup(rs.PrimaryResourceGroupId.Value, w.SiteId, ct);
                r.CompanyId = scope.CompanyId; r.SiteId = w.SiteId; r.Code = w.Code; r.Name = w.Name; r.Description = w.Description; r.IsActive = w.IsActive; r.UomId = w.UomId; r.CapacityUom = uom!;
                r.ResourceType = (ResourceType)rs.ResourceType; r.PrimaryResourceGroupId = rs.PrimaryResourceGroupId; r.DailyCapacity = rs.DailyCapacity; r.EfficiencyFactor = rs.EfficiencyFactor; r.UtilizationTarget = rs.UtilizationTarget; r.ConcurrentOperations = rs.ConcurrentOperations;
                break;
            case ResourceGroup r:
                r.CompanyId = scope.CompanyId; r.SiteId = w.SiteId; r.Code = w.Code; r.Name = w.Name; r.Description = w.Description; r.IsActive = w.IsActive; r.UomId = w.UomId; r.DefaultCapacityUom = uom!; r.AllowsParallelScheduling = w.ResourceGroup?.AllowsParallelScheduling ?? true;
                break;
            case Capability r:
                r.CompanyId = scope.CompanyId; r.Code = w.Code; r.Name = w.Name; r.Description = w.Description; r.IsActive = w.IsActive; r.UomId = w.UomId; r.Uom = uom;
                break;
            case WorkCenter r:
                var ws = w.WorkCenter ?? throw Invalid("WorkCenter", "SettingsRequired", "Work center settings are required.");
                Times(ws.QueueTimeHours, ws.WaitTimeHours, ws.MoveTimeHours);
                if (ws.Location?.Length > 200) throw Invalid("WorkCenter.Location", "TooLong", "Location has maximum 200 characters.");
                if (ws.PrimaryResourceGroupId.HasValue) await RequireGroup(ws.PrimaryResourceGroupId.Value, w.SiteId, ct);
                r.CompanyId = scope.CompanyId; r.SiteId = w.SiteId; r.Code = w.Code; r.Name = w.Name; r.Description = w.Description; r.IsActive = w.IsActive; r.PrimaryResourceGroupId = ws.PrimaryResourceGroupId; r.Location = ws.Location; r.DefaultQueueTimeHours = ws.QueueTimeHours; r.DefaultWaitTimeHours = ws.WaitTimeHours; r.DefaultMoveTimeHours = ws.MoveTimeHours;
                break;
            case OperationMaster r:
                var os = w.OperationMaster ?? throw Invalid("OperationMaster", "SettingsRequired", "Operation defaults are required.");
                Times(os.SetupTimeHours, os.RunTimePerUnitHours, os.FixedRunTimeHours, os.QueueTimeHours, os.WaitTimeHours, os.MoveTimeHours);
                if (os.MinimumCrewSize is < 1 or > 1000 || os.WorkInstructions?.Length > 4000) throw Invalid("OperationMaster", "InvalidDefaults", "Crew requires 1–1000; instructions have maximum 4000 characters.");
                if (os.DefaultWorkCenterId.HasValue) { var wc = await Get<WorkCenter>(os.DefaultWorkCenterId.Value, ct); if (!wc.IsActive || (wc.SiteId.HasValue && wc.SiteId != w.SiteId)) throw Invalid("OperationMaster.DefaultWorkCenterId", "IncompatibleWorkCenter", "Work center must be active and site-compatible."); }
                r.CompanyId = scope.CompanyId; r.SiteId = w.SiteId; r.Code = w.Code; r.Name = w.Name; r.Description = w.Description; r.IsActive = w.IsActive; r.UomId = w.UomId; r.RunRateUom = uom; r.DefaultWorkCenterId = os.DefaultWorkCenterId; r.DefaultSetupTimeHours = os.SetupTimeHours; r.DefaultRunTimePerUnitHours = os.RunTimePerUnitHours; r.DefaultFixedRunTimeHours = os.FixedRunTimeHours; r.DefaultQueueTimeHours = os.QueueTimeHours; r.DefaultWaitTimeHours = os.WaitTimeHours; r.DefaultMoveTimeHours = os.MoveTimeHours; r.DefaultMinimumCrewSize = os.MinimumCrewSize; r.DefaultWorkInstructions = os.WorkInstructions;
                break;
            case ManufacturingCalendar r:
                var cs = w.Calendar ?? throw Invalid("Calendar", "SettingsRequired", "Calendar default times are required.");
                if (cs.DefaultDayStartTime == cs.DefaultDayEndTime) throw Invalid("Calendar", "AmbiguousDayDuration", "Equal start/end times cannot represent a working day.");
                r.CompanyId = scope.CompanyId; r.Code = w.Code; r.Name = w.Name; r.Description = w.Description; r.IsActive = w.IsActive; r.DefaultDayStartTime = cs.DefaultDayStartTime; r.DefaultDayEndTime = cs.DefaultDayEndTime;
                break;
            default: throw new InvalidOperationException("Unsupported owner entity.");
        }
    }
    internal static void Times(params decimal[] times) { if (times.Any(x => x < 0 || x > 99.9999m || decimal.Round(x, 4) != x)) throw Invalid("Times", "InvalidDuration", "Durations must be nonnegative and no greater than 99.9999 hours."); }
    private static bool Active(BaseEntity e) => e switch { Resource r => r.IsActive, ResourceGroup r => r.IsActive, WorkCenter r => r.IsActive, Capability r => r.IsActive, OperationMaster r => r.IsActive, ManufacturingCalendar r => r.IsActive, _ => false };
    public async Task<CatalogView> Detail<T>(Guid id, CancellationToken ct) where T : BaseEntity { Api.RequirePermission(scope, ReadPermission); return await View(await Get<T>(id, ct), ct); }
    public async Task<IReadOnlyList<CatalogOption>> Hydrate<T>(Guid[] ids, CancellationToken ct) where T : BaseEntity
    {
        Api.RequirePermission(scope, ReadPermission);
        if (ids.Length is < 1 or > 100) throw new ApiException(400, "InvalidHydrationBatch", "Supply 1–100 IDs.");
        var fetched = await OptionQuery(Scoped<T>().Where(x => ids.Contains(x.Id)).OrderBy(x => EF.Property<string>(x, "Code")).ThenBy(x => x.Id)).ToListAsync(ct);
        return await OptionEvidence(fetched, ct);
    }
    private IQueryable<CatalogOption> OptionQuery<T>(IQueryable<T> q) where T : BaseEntity
    {
        var validScopes = store.Query<ManufacturingScopeReference>().Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId && x.IsActive && !x.IsDeleted);
        var validUoms = store.Query<ManufacturingUomReference>().Where(x => x.TenantId == scope.TenantId && x.IsActive && !x.IsDeleted).Select(x => x.Id);
        var validGroups = Scoped<ResourceGroup>().Where(x => x.IsActive);
        var validWorkCenters = Scoped<WorkCenter>().Where(x => x.IsActive);
        var hasGroup = typeof(T) == typeof(Resource) || typeof(T) == typeof(WorkCenter);
        var hasWorkCenter = typeof(T) == typeof(OperationMaster);
        var hasSite = HasSite<T>();
        var hasUom = typeof(T) == typeof(Resource) || typeof(T) == typeof(ResourceGroup) || typeof(T) == typeof(Capability) || typeof(T) == typeof(OperationMaster);
        return from x in q
               let eligible = validScopes.Any(s => s.Kind == "Company" && s.Id == scope.CompanyId)
                   && (!hasSite || EF.Property<Guid?>(x, "SiteId") == null || validScopes.Any(s => s.Kind == "Site" && s.Id == EF.Property<Guid?>(x, "SiteId")))
                   && (!hasUom || EF.Property<Guid?>(x, "UomId") == null || validUoms.Contains(EF.Property<Guid?>(x, "UomId")!.Value))
                   && (!(typeof(T) == typeof(Resource) || typeof(T) == typeof(ResourceGroup)) || EF.Property<Guid?>(x, "UomId") != null)
                   && (!hasGroup || EF.Property<Guid?>(x, "PrimaryResourceGroupId") == null || validGroups.Any(g => g.Id == EF.Property<Guid?>(x, "PrimaryResourceGroupId") && (g.SiteId == null || g.SiteId == EF.Property<Guid?>(x, "SiteId"))))
                   && (!hasWorkCenter || EF.Property<Guid?>(x, "DefaultWorkCenterId") == null || validWorkCenters.Any(w => w.Id == EF.Property<Guid?>(x, "DefaultWorkCenterId") && (w.SiteId == null || w.SiteId == EF.Property<Guid?>(x, "SiteId"))))
               select new CatalogOption(x.Id, EF.Property<string>(x, "Code"), EF.Property<string>(x, "Name"), x.Version, EF.Property<bool>(x, "IsActive"), hasSite ? EF.Property<Guid?>(x, "SiteId") : null, EF.Property<bool>(x, "IsActive") && eligible, !EF.Property<bool>(x, "IsActive") ? "Inactive" : !eligible ? "ReferenceNotReady" : null, hasUom ? EF.Property<Guid?>(x, "UomId") : null, null);
    }
    public async Task<PageResult<CatalogOption>> Search<T>(CatalogSearch request, bool options, CancellationToken ct) where T : BaseEntity
    {
        Api.RequirePermission(scope, ReadPermission);
        var q = Scoped<T>();
        if (options || !request.IncludeInactive) q = q.Where(x => EF.Property<bool>(x, "IsActive"));
        if (!string.IsNullOrWhiteSpace(request.Search)) { var text = request.Search.Trim(); if (text.Length > 200) throw new ApiException(400, "SearchTooLong", "Search is limited to 200 characters."); q = q.Where(x => EF.Property<string>(x, "Code").Contains(text) || EF.Property<string>(x, "Name").Contains(text)); }
        q = await Filter(q, request, ct);
        var fetched = await OptionQuery(q.OrderBy(x => EF.Property<string>(x, "Code")).ThenBy(x => x.Id).Skip(Api.PageOffset(request.Page, request.PageSize)).Take(Api.PageSize(request.PageSize) + 1)).ToListAsync(ct);
        return Api.Page(await OptionEvidence(fetched, ct), request.Page, request.PageSize);
    }
    private async Task<List<CatalogOption>> OptionEvidence(List<CatalogOption> options, CancellationToken ct)
    {
        var scopeIds = options.Where(x => x.SiteId.HasValue).Select(x => x.SiteId!.Value).Append(scope.CompanyId).Distinct().ToArray();
        var uomIds = options.Where(x => x.UomId.HasValue).Select(x => x.UomId!.Value).Distinct().ToArray();
        var scopes = await store.Query<ManufacturingScopeReference>().Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId && scopeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var uoms = await store.Query<ManufacturingUomReference>().Where(x => x.TenantId == scope.TenantId && uomIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        return options.Select(o =>
        {
            var evidence = new List<ReferenceEvidence>();
            foreach (var id in new Guid?[] { scope.CompanyId, o.SiteId }.Where(x => x.HasValue).Select(x => x!.Value))
            {
                scopes.TryGetValue(id, out var r);
                evidence.Add(new(id, id == scope.CompanyId ? "Company" : "Site", new(r is null ? "Unknown" : r.IsActive && !r.IsDeleted ? "Observed" : "Inactive", r?.Version ?? 0, r?.ObservedAt)));
            }
            if (o.UomId.HasValue)
            {
                uoms.TryGetValue(o.UomId.Value, out var r);
                evidence.Add(new(o.UomId.Value, "Uom", new(r is null ? "Unknown" : r.IsActive && !r.IsDeleted ? "Observed" : "Inactive", r?.Version ?? 0, r?.ObservedAt)));
            }
            var referencesReady = evidence.All(x => x.State.Status == "Observed");
            return o with { References = evidence, IsSelectable = o.IsSelectable && referencesReady, Reason = o.Reason ?? (referencesReady ? null : "ReferenceNotReady") };
        }).ToList();
    }
    private async Task<IQueryable<T>> Filter<T>(IQueryable<T> q, CatalogSearch f, CancellationToken ct) where T : BaseEntity
    {
        if (f.SiteId.HasValue) { await RequireCompany(f.SiteId, ct); if (HasSite<T>()) q = q.Where(x => EF.Property<Guid?>(x, "SiteId") == null || EF.Property<Guid?>(x, "SiteId") == f.SiteId); else if (typeof(T) != typeof(Capability)) throw Invalid("SiteId", "UnsupportedFilter", "Use a resource/work-center calendar dependency, not site."); }
        Guid? groupId = f.ResourceGroupId;
        if (f.WorkCenterId.HasValue)
        {
            var wc = await Get<WorkCenter>(f.WorkCenterId.Value, ct);
            if (!wc.IsActive) throw Invalid("WorkCenterId", "InactiveParent", "Work center is inactive.");
            if (f.SiteId.HasValue && wc.SiteId.HasValue && wc.SiteId != f.SiteId) throw Invalid("WorkCenterId", "IncompatibleSite", "Work center does not belong to selected site.");
            if (groupId.HasValue && groupId != wc.PrimaryResourceGroupId) throw Invalid("ResourceGroupId", "IncompatibleParent", "Group conflicts with work center.");
            groupId = wc.PrimaryResourceGroupId;
            if (typeof(T) == typeof(OperationMaster)) q = q.Where(x => EF.Property<Guid?>(x, "DefaultWorkCenterId") == wc.Id);
            else if (typeof(T) != typeof(Resource) && typeof(T) != typeof(Capability) && typeof(T) != typeof(ManufacturingCalendar)) throw Invalid("WorkCenterId", "UnsupportedFilter", "This catalog does not depend on a work center.");
            else if (typeof(T) != typeof(ManufacturingCalendar) && groupId == null) return q.Where(x => false);
        }
        if (typeof(T) == typeof(Resource))
        {
            if (f.ResourceId.HasValue) throw Invalid("ResourceId", "UnsupportedFilter", "Use ID hydration for resources.");
            if (groupId.HasValue) { if (!(await Get<ResourceGroup>(groupId.Value, ct)).IsActive) throw Invalid("ResourceGroupId", "InactiveParent", "Selected resource group is inactive."); var members = Children<ResourceGroupAssignment>().Where(x => x.ResourceGroupId == groupId).Select(x => x.ResourceId); q = q.Where(x => EF.Property<Guid?>(x, "PrimaryResourceGroupId") == groupId || members.Contains(x.Id)); }
            if (f.CapabilityId.HasValue) { if (!(await Get<Capability>(f.CapabilityId.Value, ct)).IsActive) throw Invalid("CapabilityId", "InactiveParent", "Selected capability is inactive."); var members = Children<ResourceCapability>().Where(x => x.CapabilityId == f.CapabilityId).Select(x => x.ResourceId); q = q.Where(x => members.Contains(x.Id)); }
        }
        else if (typeof(T) == typeof(Capability))
        {
            if (f.CapabilityId.HasValue) throw Invalid("CapabilityId", "UnsupportedFilter", "Use ID hydration for capabilities.");
            var resources = Scoped<Resource>().Where(x => x.IsActive);
            if (f.SiteId.HasValue) resources = resources.Where(x => x.SiteId == null || x.SiteId == f.SiteId);
            if (f.ResourceId.HasValue) { await Get<Resource>(f.ResourceId.Value, ct); resources = resources.Where(x => x.Id == f.ResourceId); }
            if (groupId.HasValue) { if (!(await Get<ResourceGroup>(groupId.Value, ct)).IsActive) throw Invalid("ResourceGroupId", "InactiveParent", "Selected resource group is inactive."); var members = Children<ResourceGroupAssignment>().Where(x => x.ResourceGroupId == groupId).Select(x => x.ResourceId); resources = resources.Where(x => x.PrimaryResourceGroupId == groupId || members.Contains(x.Id)); }
            if (f.SiteId.HasValue || f.ResourceId.HasValue || groupId.HasValue) { var ids = resources.Select(x => x.Id); var caps = Children<ResourceCapability>().Where(x => ids.Contains(x.ResourceId)).Select(x => x.CapabilityId); q = q.Where(x => caps.Contains(x.Id)); }
        }
        else if (typeof(T) == typeof(ManufacturingCalendar))
        {
            if (f.CapabilityId.HasValue) throw Invalid("CapabilityId", "UnsupportedFilter", "Calendars require concrete targets.");
            if (f.ResourceId.HasValue || f.WorkCenterId.HasValue || groupId.HasValue)
            {
                if (f.ResourceId.HasValue) await Get<Resource>(f.ResourceId.Value, ct);
                if (groupId.HasValue) if (!(await Get<ResourceGroup>(groupId.Value, ct)).IsActive) throw Invalid("ResourceGroupId", "InactiveParent", "Selected resource group is inactive.");
                var calendars = Children<ResourceCalendarAssignment>().Where(x => (x.TargetType == CalendarAssignmentTarget.Resource && x.TargetId == f.ResourceId) || (x.TargetType == CalendarAssignmentTarget.WorkCenter && x.TargetId == f.WorkCenterId) || (x.TargetType == CalendarAssignmentTarget.ResourceGroup && x.TargetId == groupId)).Select(x => x.ManufacturingCalendarId);
                q = q.Where(x => calendars.Contains(x.Id));
            }
        }
        else if (f.ResourceId.HasValue || f.CapabilityId.HasValue || f.ResourceGroupId.HasValue) throw Invalid("Filters", "UnsupportedFilter", "This catalog does not support resource/capability/group dependencies.");
        return q;
    }
}
