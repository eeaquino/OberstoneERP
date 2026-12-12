using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed class ManufacturingCostRateService(IModuleStore<ManufacturingCommonModule> store, IRequestScope scope, ManufacturingCatalogService catalogs)
{
    public const string Root = "/api/v1/manufacturing-cost-rates";
    private IQueryable<ManufacturingCostRate> Rates => store.Query<ManufacturingCostRate>().Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId);
    private async Task<ManufacturingCostRate> Get(Guid id, CancellationToken ct) => await Rates.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApiException(404, "not_found", "Cost rate was not found in this scope.");
    private static ApiException Invalid(string field, string code, string message) => new(422, code, message, field);
    private static string Kind(string? value, string field, params string[] allowed) => allowed.FirstOrDefault(x => string.Equals(x, value?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? throw Invalid(field, "UnsupportedCode", $"Use one of: {string.Join(", ", allowed)}.");
    private static void Shape(CostRateWrite w)
    {
        w.TargetKind = Kind(w.TargetKind, "TargetKind", "WorkCenter", "ResourceGroup", "Resource");
        w.RateKind = Kind(w.RateKind, "RateKind", "Labor", "Machine", "Overhead");
        if (w.TargetId == Guid.Empty) throw Invalid("TargetId", "TargetRequired", "A scoped manufacturing target ID is required.");
        if (w.CurrencyId == Guid.Empty) throw Invalid("CurrencyId", "CurrencyRequired", "An explicit currency ID is required; no implicit company currency or FX conversion.");
        if (w.AmountPerHour < 0 || w.AmountPerHour > 999999999999.999999m || decimal.Round(w.AmountPerHour, 6) != w.AmountPerHour) throw Invalid("AmountPerHour", "InvalidRateAmount", "Use a nonnegative decimal(18,6) hourly amount. Zero is an explicit free rate, not an unavailable-rate fallback.");
        if (w.EffectiveFrom == default || w.EffectiveTo <= w.EffectiveFrom) throw Invalid("EffectiveFrom", "InvalidEffectivity", "Provide a nonempty half-open [EffectiveFrom,EffectiveTo) business-date interval.");
    }
    private static CostRateWrite Values(ManufacturingCostRate r) => new() { TargetKind = r.TargetKind, TargetId = r.TargetId, RateKind = r.RateKind, CurrencyId = r.CurrencyId, AmountPerHour = r.AmountPerHour, EffectiveFrom = r.EffectiveFrom, EffectiveTo = r.EffectiveTo };
    private static void Apply(ManufacturingCostRate r, CostRateWrite w) { r.TargetKind = w.TargetKind; r.TargetId = w.TargetId; r.RateKind = w.RateKind; r.CurrencyId = w.CurrencyId; r.AmountPerHour = w.AmountPerHour; r.EffectiveFrom = w.EffectiveFrom; r.EffectiveTo = w.EffectiveTo; }
    private async Task<ReferenceState> Company(CancellationToken ct)
    {
        var r = await store.Query<ManufacturingScopeReference>().SingleOrDefaultAsync(x => x.Id == scope.CompanyId && x.Kind == "Company" && x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId, ct);
        return new(r is null ? "Unknown" : r.IsActive && !r.IsDeleted ? "Observed" : "Inactive", r?.Version ?? 0, r?.ObservedAt);
    }
    private async Task<CostRateCurrency> Currency(Guid id, CancellationToken ct)
    {
        var r = await store.Query<ManufacturingCurrencyReference>().SingleOrDefaultAsync(x => x.Id == id && x.TenantId == scope.TenantId && x.CompanyId == Guid.Empty, ct);
        return new(id, r?.Code, r?.Name, r?.DecimalPlaces, new(r is null ? "Unknown" : !r.IsActive || r.IsDeleted ? "Inactive" : !r.DecimalPlaces.HasValue ? "Unknown" : "Observed", r?.Version ?? 0, r?.ObservedAt));
    }
    private async Task<ReferenceState?> SiteEvidence(Guid? id, CancellationToken ct)
    {
        if (id == null) return null;
        var r = await store.Query<ManufacturingScopeReference>().SingleOrDefaultAsync(x => x.Id == id && x.Kind == "Site" && x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId, ct);
        return new(r is null ? "Unknown" : r.IsActive && !r.IsDeleted ? "Observed" : "Inactive", r?.Version ?? 0, r?.ObservedAt);
    }
    private async Task<CostRateTarget> Target(string kind, Guid id, CancellationToken ct)
    {
        try
        {
            switch (kind)
            {
                case "Resource": { var r = await catalogs.Get<Resource>(id, ct); return new(r.Id, kind, r.Code, r.Name, r.Version, r.IsActive, r.SiteId, await SiteEvidence(r.SiteId, ct)); }
                case "ResourceGroup": { var r = await catalogs.Get<ResourceGroup>(id, ct); return new(r.Id, kind, r.Code, r.Name, r.Version, r.IsActive, r.SiteId, await SiteEvidence(r.SiteId, ct)); }
                case "WorkCenter": { var r = await catalogs.Get<WorkCenter>(id, ct); return new(r.Id, kind, r.Code, r.Name, r.Version, r.IsActive, r.SiteId, await SiteEvidence(r.SiteId, ct)); }
                default: return new(id, kind, "", "Unsupported target", 0, false);
            }
        }
        catch (ApiException ex) when (ex.Status == 404) { return new(id, kind, "", "Unavailable in this scope", 0, false); }
    }
    private async Task<bool> Overlap(CostRateWrite w, Guid? id, CancellationToken ct)
    {
        var end = w.EffectiveTo;
        return await Rates.AnyAsync(x => x.Id != (id ?? Guid.Empty) && x.Status == "Approved" && x.IsActive && x.TargetKind == w.TargetKind && x.TargetId == w.TargetId && x.RateKind == w.RateKind && x.CurrencyId == w.CurrencyId && (end == null || x.EffectiveFrom < end) && (x.EffectiveTo == null || w.EffectiveFrom < x.EffectiveTo), ct);
    }
    private async Task<CostRateValidation> Evidence(CostRateWrite w, Guid? id, bool archived, CancellationToken ct)
    {
        var company = await Company(ct); var currency = await Currency(w.CurrencyId, ct); var target = await Target(w.TargetKind, w.TargetId, ct);
        var issues = new List<ValidationIssue>();
        if (company.Status != "Observed") issues.Add(new("Company", "ReferenceNotReady", "Active company evidence is required."));
        if (!target.IsEligible) issues.Add(new("TargetId", "TargetNotEligible", "Target must be an active owner catalog in the current company."));
        if (currency.State.Status != "Observed") issues.Add(new("CurrencyId", "ReferenceNotReady", "Active tenant-global currency evidence and precision is required; wait for the owner snapshot or select an eligible currency."));
        if (await Overlap(w, id, ct)) issues.Add(new("EffectiveFrom", "AmbiguousApprovedRate", "An active approved rate for this target/kind/currency overlaps this interval."));
        if (archived) issues.Add(new("Status", "ArchivedRate", "Archived rate versions remain historical and are never selectable."));
        return new(new(issues.Count == 0, issues), target, currency, company);
    }
    private async Task<CostRateView> View(ManufacturingCostRate r, CancellationToken ct)
    {
        var evidence = await Evidence(Values(r), r.Id, r.Status == "Archived", ct);
        return new(r.Id, r.Version, r.TargetKind, r.TargetId, r.RateKind, r.CurrencyId, r.AmountPerHour, r.EffectiveFrom, r.EffectiveTo, r.Status, r.IsActive, r.ClonedFromId, evidence.Target, evidence.Currency, evidence.Company, evidence.Validation, r.CreatedAt, r.ModifiedAt, r.CreatedBy, r.ModifiedBy, r.ApprovedAt.HasValue && r.ApprovedBy.HasValue ? new(r.ApprovedAt.Value, r.ApprovedBy.Value, r.ApprovedCurrencyVersion, r.ApprovedTargetVersion, r.ApprovedCompanyVersion, r.ApprovedSiteVersion) : null);
    }
    private Task Publish(ManufacturingCostRate r, CancellationToken ct) => store.PublishAsync(new ManufacturingCostRateChangedV1 { EventId = Guid.CreateVersion7(), TenantId = r.TenantId, CompanyId = r.CompanyId, Id = r.Id, Version = r.Version, TargetKind = r.TargetKind, TargetId = r.TargetId, RateKind = r.RateKind, CurrencyId = r.CurrencyId, AmountPerHour = r.AmountPerHour, EffectiveFrom = r.EffectiveFrom, EffectiveTo = r.EffectiveTo, Status = r.Status, IsActive = r.IsActive }, ct);
    public Task<CostRateView> Save(Guid? id, CostRateWrite w, HttpContext http, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.WritePermission);
        Shape(w);
        return store.WriteAsync(async token =>
        {
            var r = id.HasValue ? await Get(id.Value, token) : new ManufacturingCostRate();
            if (id.HasValue) { Api.RequireVersion(http, r.Version); if (r.Status != "Draft") throw new ApiException(409, "ImmutableRateVersion", "Approved/archived rate definitions cannot be edited; clone a new draft."); }
            if ((await Company(token)).Status != "Observed") throw Invalid("Company", "ReferenceNotReady", "Active company evidence is required before creating/updating rates.");
            var target = await Target(w.TargetKind, w.TargetId, token);
            if (!target.IsEligible) throw Invalid("TargetId", "TargetNotEligible", "Select an active current-company owner target.");
            Apply(r, w); r.Status = "Draft"; r.IsActive = false;
            if (id.HasValue) Api.Changed(r, scope); else { Api.NewEntity(r, scope); r.IsActive = false; store.Add(r); }
            await store.SaveChangesAsync(token); await Publish(r, token); return await View(r, token);
        }, ct);
    }
    private async Task Guard(ManufacturingCostRate r, CancellationToken ct)
    {
        var guard = await store.Query<ManufacturingCostRateGuard>().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId && x.TargetKind == r.TargetKind && x.TargetId == r.TargetId && x.RateKind == r.RateKind && x.CurrencyId == r.CurrencyId, ct);
        if (guard == null) { guard = new() { TargetKind = r.TargetKind, TargetId = r.TargetId, RateKind = r.RateKind, CurrencyId = r.CurrencyId }; Api.NewEntity(guard, scope); store.Add(guard); }
        else Api.Changed(guard, scope);
        // Acquire the durable tuple write/concurrency lock before checking the date range.
        // Unique guard key handles racing first approvals; host Serializable/retry protects predicate reads.
        await store.SaveChangesAsync(ct);
    }
    public Task<CostRateView> Approve(Guid id, HttpContext http, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.ActivatePermission);
        return store.WriteAsync(async token =>
        {
            var r = await Get(id, token); Api.RequireVersion(http, r.Version);
            if (r.Status != "Draft") throw new ApiException(409, "InvalidRateTransition", "Only a draft rate can be approved.");
            Shape(Values(r)); await Guard(r, token);
            var evidence = await Evidence(Values(r), r.Id, false, token);
            if (!evidence.Validation.IsReady) { var issue = evidence.Validation.Issues.First(); throw Invalid(issue.Field, issue.Code, issue.Message); }
            r.Status = "Approved"; r.IsActive = true;
            r.ApprovedAt = DateTimeOffset.UtcNow; r.ApprovedBy = scope.UserId;
            r.ApprovedCurrencyVersion = evidence.Currency.State.SourceVersion; r.ApprovedTargetVersion = evidence.Target.Version; r.ApprovedCompanyVersion = evidence.Company.SourceVersion; r.ApprovedSiteVersion = evidence.Target.SiteState?.SourceVersion;
            Api.Changed(r, scope);
            await store.SaveChangesAsync(token); await Publish(r, token); return await View(r, token);
        }, ct);
    }
    public Task<CostRateView> Archive(Guid id, HttpContext http, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.WritePermission);
        return store.WriteAsync(async token =>
        {
            var r = await Get(id, token); Api.RequireVersion(http, r.Version);
            if (r.Status == "Archived") throw new ApiException(409, "InvalidRateTransition", "Rate is already archived.");
            if (r.Status == "Approved") { Api.RequirePermission(scope, ManufacturingCatalogService.ActivatePermission); await Guard(r, token); }
            r.Status = "Archived"; r.IsActive = false; Api.Changed(r, scope);
            await store.SaveChangesAsync(token); await Publish(r, token); return await View(r, token);
        }, ct);
    }
    public Task<CostRateView> Clone(Guid id, HttpContext http, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.WritePermission);
        return store.WriteAsync(async token =>
        {
            var source = await Get(id, token); Api.RequireVersion(http, source.Version);
            if ((await Company(token)).Status != "Observed") throw Invalid("Company", "ReferenceNotReady", "Active company evidence is required.");
            var r = new ManufacturingCostRate(); Apply(r, Values(source)); Api.NewEntity(r, scope); r.ClonedFromId = source.Id; r.Status = "Draft"; r.IsActive = false; store.Add(r);
            await store.SaveChangesAsync(token); await Publish(r, token); return await View(r, token);
        }, ct);
    }
    public async Task<CostRateView> Detail(Guid id, CancellationToken ct) { Api.RequirePermission(scope, ManufacturingCatalogService.ReadPermission); return await View(await Get(id, ct), ct); }
    public async Task<IReadOnlyList<CostRateView>> Hydrate(Guid[] ids, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.ReadPermission);
        if (ids.Length is < 1 or > 100) throw new ApiException(400, "InvalidHydrationBatch", "Supply 1–100 rate-version IDs.");
        var records = await Rates.Where(x => ids.Contains(x.Id)).OrderBy(x => x.TargetKind).ThenBy(x => x.TargetId).ThenBy(x => x.RateKind).ThenBy(x => x.EffectiveFrom).ThenBy(x => x.Id).ToListAsync(ct);
        var result = new List<CostRateView>(); foreach (var r in records) result.Add(await View(r, ct)); return result;
    }
    public async Task<PageResult<CostRateView>> Search(CostRateSearch f, bool options, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.ReadPermission);
        var q = Rates;
        if (f.TargetKind != null) { var kind = Kind(f.TargetKind, "TargetKind", "WorkCenter", "ResourceGroup", "Resource"); q = q.Where(x => x.TargetKind == kind); }
        if (f.TargetId.HasValue) q = q.Where(x => x.TargetId == f.TargetId);
        if (f.RateKind != null) { var kind = Kind(f.RateKind, "RateKind", "Labor", "Machine", "Overhead"); q = q.Where(x => x.RateKind == kind); }
        if (f.CurrencyId.HasValue) q = q.Where(x => x.CurrencyId == f.CurrencyId);
        if (f.Status != null) { var status = Kind(f.Status, "Status", "Draft", "Approved", "Archived"); q = q.Where(x => x.Status == status); }
        if (options) q = q.Where(x => x.Status == "Approved" && x.IsActive);
        if (f.EffectiveDate.HasValue) q = q.Where(x => x.EffectiveFrom <= f.EffectiveDate && (x.EffectiveTo == null || f.EffectiveDate < x.EffectiveTo));
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var text = f.Search.Trim().ToUpperInvariant(); if (text.Length > 200) throw new ApiException(400, "SearchTooLong", "Search is limited to 200 characters.");
            var resources = catalogs.Scoped<Resource>().Where(x => x.Code.ToUpper().Contains(text) || x.Name.ToUpper().Contains(text)).Select(x => x.Id);
            var groups = catalogs.Scoped<ResourceGroup>().Where(x => x.Code.ToUpper().Contains(text) || x.Name.ToUpper().Contains(text)).Select(x => x.Id);
            var centers = catalogs.Scoped<WorkCenter>().Where(x => x.Code.ToUpper().Contains(text) || x.Name.ToUpper().Contains(text)).Select(x => x.Id);
            var currencies = store.Query<ManufacturingCurrencyReference>().Where(x => x.TenantId == scope.TenantId && (x.Code.ToUpper().Contains(text) || x.Name.ToUpper().Contains(text))).Select(x => x.Id);
            q = q.Where(x => x.RateKind.ToUpper().Contains(text) || currencies.Contains(x.CurrencyId) || (x.TargetKind == "Resource" && resources.Contains(x.TargetId)) || (x.TargetKind == "ResourceGroup" && groups.Contains(x.TargetId)) || (x.TargetKind == "WorkCenter" && centers.Contains(x.TargetId)));
        }
        var rows = await q.OrderBy(x => x.TargetKind).ThenBy(x => x.TargetId).ThenBy(x => x.RateKind).ThenBy(x => x.CurrencyId).ThenBy(x => x.EffectiveFrom).ThenBy(x => x.Id).Skip(Api.PageOffset(f.Page, f.PageSize)).Take(Api.PageSize(f.PageSize) + 1).ToListAsync(ct);
        var views = new List<CostRateView>(); foreach (var r in rows) views.Add(await View(r, ct)); return Api.Page(views, f.Page, f.PageSize);
    }
    public async Task<CostRateValidation> Validate(CostRateWrite values, Guid? id, CancellationToken ct)
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.ReadPermission);
        if (id.HasValue)
        {
            var current = await Get(id.Value, ct);
            if (current.Status != "Draft")
            {
                var evidence = await Evidence(Values(current), current.Id, current.Status == "Archived", ct);
                return evidence with { Validation = new(false, [new("Status", "ImmutableRateVersion", "Approved/archived economic definitions cannot be edited; clone a draft. Read detail for current historical eligibility.")]) };
            }
        }
        try { Shape(values); return await Evidence(values, id, false, ct); }
        catch (ApiException e) when (e.Status == 422) { return new(new(false, [new(e.Field ?? "Rate", e.Code, e.Message)]), new(values.TargetId, values.TargetKind, "", "Unvalidated", 0, false), new(values.CurrencyId, null, null, null, new("Unknown", 0, null)), new("Unknown", 0, null)); }
    }
    public Task<int> Export(int page, int pageSize, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Manufacturing.Common.Export");
        return store.WriteAsync(async token => { var rows = await Rates.OrderBy(x => x.Id).Skip(Api.PageOffset(page, pageSize)).Take(Api.PageSize(pageSize)).ToListAsync(token); foreach (var r in rows) await Publish(r, token); return rows.Count; }, ct);
    }
    public object Metadata()
    {
        Api.RequirePermission(scope, ManufacturingCatalogService.ReadPermission);
        return new { Resource = Root, Authority = "Explicit nominal manufacturing rates; never read/reinterpret legacy Resource.HourlyCostRate", TargetKinds = new[] { "WorkCenter", "ResourceGroup", "Resource" }, RateKinds = new[] { "Labor", "Machine", "Overhead" }, Statuses = new[] { "Draft", "Approved", "Archived" }, Required = new[] { "TargetKind", "TargetId", "RateKind", "CurrencyId", "AmountPerHour", "EffectiveFrom" }, Optional = new[] { "EffectiveTo" }, Precision = new { AmountPerHour = "decimal(18,6)", Minimum = 0, Maximum = 999999999999.999999m }, Limits = new { PageSize = 100, Hydration = 100 }, Units = new { Rate = "Currency units per nominal hour", Effectivity = "DateOnly [from,to)", Audit = "UTC" }, Transitions = new { Draft = new[] { "Update", "Approve", "Archive", "Clone" }, Approved = new[] { "Archive", "Clone" }, Archived = new[] { "Clone" } }, Permissions = new { Read = ManufacturingCatalogService.ReadPermission, Maintain = ManufacturingCatalogService.WritePermission, Approve = ManufacturingCatalogService.ActivatePermission, ArchiveApproved = ManufacturingCatalogService.ActivatePermission, Export = "Manufacturing.Common.Export" }, AllowedActions = new { Create = scope.HasPermission(ManufacturingCatalogService.WritePermission), Clone = scope.HasPermission(ManufacturingCatalogService.WritePermission), Approve = scope.HasPermission(ManufacturingCatalogService.ActivatePermission), ArchiveDraft = scope.HasPermission(ManufacturingCatalogService.WritePermission), ArchiveApproved = scope.HasPermission(ManufacturingCatalogService.WritePermission) && scope.HasPermission(ManufacturingCatalogService.ActivatePermission), Export = scope.HasPermission("Manufacturing.Common.Export") }, InvalidationHints = new[] { "Changing TargetKind clears TargetId and changes its authoritative lookup", "Changing target, rate kind, currency or dates invalidates prior overlap validation", "Currency/target/site deactivation invalidates current eligibility without changing historical approval evidence" }, Lookups = new { WorkCenters = "/api/v1/work-centers/options", ResourceGroups = "/api/v1/resource-groups/options", Resources = "/api/v1/resources/options", Currencies = "/api/v1/currencies/options" }, Rules = new[] { "Drafts may retain unresolved currency evidence, but never become selectable", "Approve requires active company/target and observed active currency precision", "Approved economic definitions are immutable; clone produces a new draft-version identity", "Approved intervals may not overlap for the same tenant/company/target/rate kind/currency", "Tuple guard plus Serializable transaction arbitrates concurrent range approval", "No currency conversion or implicit zero/unavailable-rate fallback", "Archived snapshots retain immutable definition and version tombstones", "Every mutation publishes the exact full rate version in the owner's atomic outbox", "If-Match required for update/approve/archive/clone; host durable idempotency applies mutations" }, Unsupported = new[] { "Actual labor/machine/GL posting", "Stock movements", "Finite scheduling", "Approved standard cost publication", "Automatic target fallback precedence", "Currency conversion" } };
    }
}
