using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed partial class ManufacturingCatalogService
{
    public object Metadata<T>(string catalog) where T : BaseEntity
    {
        Api.RequirePermission(scope, ReadPermission);
        var kind = Kind<T>();
        return new
        {
            Kind = kind, Resource = "/api/v1/" + catalog,
            Required = kind switch { "Resource" => new[] { "Code", "Name", "UomId", "Resource" }, "ResourceGroup" => new[] { "Code", "Name", "UomId" }, "WorkCenter" => new[] { "Code", "Name", "WorkCenter" }, "OperationMaster" => new[] { "Code", "Name", "OperationMaster" }, "Calendar" => new[] { "Code", "Name", "Calendar" }, _ => new[] { "Code", "Name" } },
            Optional = new[] { "Description", "IsActive" }, SiteApplicable = HasSite<T>(),
            Lengths = new { Code = 50, Name = 200, Description = 500, Location = 200, WorkInstructions = 4000 },
            Limits = new { MaxPageSize = 100, MaxHydration = 100, MaxChildrenPerSection = 100, MinimumCrewSize = 1, MaxCrewSize = 1000, MinimumEfficiencyExclusive = 0, MaxEfficiency = 9.999m, MinimumProficiency = 0, MaximumProficiency = 1, MaximumDurationHours = 99.9999m, DurationDecimalPlaces = 4, CapacityDecimalPlaces = 4, FactorDecimalPlaces = 3 },
            Units = new { Times = "Hours", ShiftTimes = "Local whole-minute TimeOnly", Breaks = "Minutes", Capacity = "Canonical UomId", Effectivity = "Business DateOnly [from,to)", Audit = "UTC" },
            DefaultSources = new { OperationDefaults = "Owner master; routing explicitly copies defaults and pins observed source version", Calendar = "Explicit shifts/exceptions; default day times are display defaults, not a scheduling engine" },
            Permissions = new { Read = ReadPermission, Maintain = WritePermission, Deactivate = DeactivatePermission, Activate = ActivatePermission, Export = "Manufacturing.Common.Export" },
            AllowedActions = new { Read = true, Maintain = scope.HasPermission(WritePermission), Deactivate = scope.HasPermission(DeactivatePermission), Activate = scope.HasPermission(ActivatePermission), Export = scope.HasPermission("Manufacturing.Common.Export") },
            ResourceTypes = Enum.GetValues<ResourceType>().Select(x => new { Code = (int)x, Label = x.ToString() }),
            ExceptionTypes = Enum.GetValues<CalendarExceptionType>().Select(x => new { Code = (int)x, Label = x.ToString() }),
            AssignmentTargets = Enum.GetValues<CalendarAssignmentTarget>().Select(x => new { Code = (int)x, Label = x.ToString() }),
            Lookups = new { Sites = "/api/v1/sites/options", Uoms = "/api/v1/uoms/options", WorkCenters = "/api/v1/work-centers/options", Resources = "/api/v1/resources/options", ResourceGroups = "/api/v1/resource-groups/options", Capabilities = "/api/v1/capabilities/options", Calendars = "/api/v1/manufacturing-calendars/options" },
            DependentFilters = kind switch { "Resource" => new[] { "SiteId", "WorkCenterId", "ResourceGroupId", "CapabilityId" }, "Capability" => new[] { "SiteId", "WorkCenterId", "ResourceGroupId", "ResourceId" }, "OperationMaster" => new[] { "SiteId", "WorkCenterId" }, "Calendar" => new[] { "WorkCenterId", "ResourceGroupId", "ResourceId" }, _ => new[] { "SiteId" } },
            InvalidationHints = new[] { "SiteId changes invalidate work center/resource/group selections", "WorkCenterId changes invalidate resource/capability selections", "Catalog deactivation invalidates downstream readiness when full snapshot is consumed" },
            Concurrency = "Strong If-Match ETag required for existing aggregates; child collection replacement advances parent Version",
            ChildMaintenance = "PUT complete bounded collection; omit child Id for creation, retain owned Id for update, omit existing child to remove. Parent ETag required. Retain child ID for the same association/code/date; those child identity keys are immutable.",
            Unsupported = new[] { "Production dispatch/execution", "Finite-capacity scheduling", "Legacy HourlyCostRate editing (use the separate explicit manufacturing-cost-rates API for nominal rates)", "Standard cost or execution cost approval", "Automatic default/calendar inheritance", "Synchronous cross-owner calls", "Cross-owner use locks" },
            Bootstrap = "POST reference-snapshots with Page/PageSize publishes complete current owner snapshots in scoped atomic outbox writes. Repeat pages with delta replay enabled; fresh event IDs preserve source versions. Deleted masters remain outside supported API; deactivate rather than delete."
        };
    }
    public async Task<ValidationResult> Validate<T>(CatalogWrite values, CancellationToken ct, Guid? id = null) where T : BaseEntity, new()
    {
        Api.RequirePermission(scope, ReadPermission);
        try
        {
            if (id.HasValue)
            {
                var current = await Get<T>(id.Value, ct);
                if (HasSite<T>() && Values(current).SiteId != values.SiteId) return new(false, [new("SiteId", "ImmutableCatalogSite", "Create a new identity instead of moving a referenced catalog between sites.")]);
            }
            await Apply(new T(), values, ct);
            if (await OwnedIncludingDeleted<T>().AnyAsync(x => x.Id != (id ?? Guid.Empty) && EF.Property<string>(x, "Code").Trim().ToUpper() == values.Code, ct)) return new(false, [new("Code", "DuplicateCode", "Code is already reserved in this company.")]);
            return new(true, []);
        }
        catch (ApiException ex) when (ex.Status is 400 or 404 or 409 or 422) { return new(false, [new(ex.Field ?? "Reference", ex.Code, ex.Message)]); }
    }
    public Task<CatalogView> Deactivate<T>(Guid id, HttpContext http, CancellationToken ct) where T : BaseEntity
    {
        Api.RequirePermission(scope, DeactivatePermission);
        return store.WriteAsync(async token =>
        {
            var e = await Get<T>(id, token); Api.RequireVersion(http, e.Version);
            switch (e) { case Resource r: r.IsActive = false; break; case ResourceGroup r: r.IsActive = false; break; case Capability r: r.IsActive = false; break; case WorkCenter r: r.IsActive = false; break; case OperationMaster r: r.IsActive = false; break; case ManufacturingCalendar r: r.IsActive = false; break; }
            Changed(e); await store.SaveChangesAsync(token); await Publish(e, token); return await View(e, token);
        }, ct);
    }
}
