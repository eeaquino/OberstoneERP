using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using OberstoneERP.Setup;

static class CostRateRegression
{
    public static async Task Run(CatalogDb db, TestScope scope, TestStore store, ManufacturingCatalogService catalogs, Guid centerId, Guid groupId, Guid siteId, Guid uomId)
    {
        var service = new ManufacturingCostRateService(store, scope, catalogs);
        var currencyHandler = new ManufacturingCurrencyReferenceHandler(store);
        var currencyId = Guid.NewGuid();
        var input = new CostRateWrite { TargetKind = "workcenter", TargetId = centerId, RateKind = "labor", CurrencyId = currencyId, AmountPerHour = 12.5m, EffectiveFrom = new(2026, 1, 1), EffectiveTo = new(2027, 1, 1) };
        var draft = await service.Save(null, input, Http(), default);
        Check(draft.Status == "Draft" && !draft.IsActive && !draft.IsSelectable && draft.Validation.Issues.Any(x => x.Code == "ReferenceNotReady"), "Cost-rate drafts retain unresolved currency but never pretend selectable");
        await Expect(422, () => service.Approve(draft.Id, Http(draft.Version), default), "Unknown currency blocks rate approval");
        Check(!await db.Set<ManufacturingCostRateGuard>().AnyAsync(), "Rejected approval rolls back newly acquired tuple guard");
        var snapshot = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = scope.TenantId, Id = currencyId, Version = 2, Kind = "Currency", Code = "USD", Name = "US Dollar", Symbol = "$", DecimalPlaces = 2, IsActive = true };
        await currencyHandler.HandleAsync(snapshot);
        await currencyHandler.HandleAsync(snapshot with { EventId = Guid.NewGuid(), Version = 1, IsActive = false });
        Check((await service.Detail(draft.Id, default)).Currency.State.SourceVersion == 2 && (await service.Detail(draft.Id, default)).Validation.IsReady, "Currency full snapshots are monotonic and approval evidence exposes exact version");
        var approved = await service.Approve(draft.Id, Http(draft.Version), default);
        Check(approved.Status == "Approved" && approved.IsActive && approved.IsSelectable && approved.Version == 2, "Approval produces exact immutable rate-version snapshot");
        var published = (await db.Set<OutboxRow>().ToListAsync()).Where(x => x.Json.Contains("\"AmountPerHour\":", StringComparison.Ordinal)).Select(x => System.Text.Json.JsonSerializer.Deserialize<ManufacturingCostRateChangedV1>(x.Json)).Last(x => x!.Id == approved.Id && x.Version == approved.Version)!;
        Check(published.AmountPerHour == 12.5m && published.TargetKind == "WorkCenter" && published.RateKind == "Labor" && published.CurrencyId == currencyId && published.Status == "Approved", "Published cost-rate contract is executable complete scalar snapshot");
        await Expect(409, () => service.Save(approved.Id, Copy(approved, amount: 99), Http(approved.Version), default), "Approved economic definition is immutable");
        await Expect(428, () => service.Clone(approved.Id, Http(), default), "Clone requires source ETag");
        await Expect(412, () => service.Clone(approved.Id, Http(1), default), "Stale rate ETag rejected");
        var clone = await service.Clone(approved.Id, Http(approved.Version), default);
        Check(clone.Id != approved.Id && clone.Version == 1 && clone.Status == "Draft" && clone.ClonedFromId == approved.Id && clone.Validation.Issues.Any(x => x.Code == "AmbiguousApprovedRate"), "Clone preserves provenance and new draft identity; copied overlapping dates are not falsely ready");
        clone = await service.Save(clone.Id, Copy(clone, from: new(2027, 1, 1), openEnd: true, amount: 13), Http(clone.Version), default);
        clone = await service.Approve(clone.Id, Http(clone.Version), default);
        Check(clone.Status == "Approved" && clone.Version == 3 && (await service.Search(new() { TargetKind = "WorkCenter", TargetId = centerId, RateKind = "Labor", CurrencyId = currencyId, EffectiveDate = new(2027, 1, 1) }, true, default)).Items.Single().Id == clone.Id, "Adjacent half-open approved intervals are unambiguous at the boundary");
        var conflict = await service.Save(null, new() { TargetKind = "WorkCenter", TargetId = centerId, RateKind = "Labor", CurrencyId = currencyId, AmountPerHour = 100, EffectiveFrom = new(2026, 6, 1), EffectiveTo = new(2028, 1, 1) }, Http(), default);
        var guardBefore = await db.Set<ManufacturingCostRateGuard>().SingleAsync(); var guardVersion = guardBefore.Version;
        var eventsBefore = await db.Set<OutboxRow>().CountAsync();
        await Expect(422, () => service.Approve(conflict.Id, Http(conflict.Version), default), "Overlapping approved rate for exact tuple rejected");
        Check((await db.Set<ManufacturingCostRateGuard>().SingleAsync()).Version == guardVersion && (await service.Detail(conflict.Id, default)).Status == "Draft" && await db.Set<OutboxRow>().CountAsync() == eventsBefore, "Overlap rejection atomically rolls back guard, business state and outbox");
        var free = await service.Save(null, new() { TargetKind = "WorkCenter", TargetId = centerId, RateKind = "Machine", CurrencyId = currencyId, AmountPerHour = 0, EffectiveFrom = new(2026, 1, 1) }, Http(), default);
        free = await service.Approve(free.Id, Http(free.Version), default);
        Check(free.IsSelectable && free.AmountPerHour == 0, "Distinct rate kinds can overlap and explicit free rate is not missing-rate fallback");
        var precision = await service.Validate(new() { TargetKind = "ResourceGroup", TargetId = groupId, RateKind = "Overhead", CurrencyId = currencyId, AmountPerHour = .0000001m, EffectiveFrom = new(2026, 1, 1) }, null, default);
        Check(!precision.Validation.IsReady && precision.Validation.Issues.Single().Code == "InvalidRateAmount", "Rate precision overflow is rejected rather than rounded silently");
        await currencyHandler.HandleAsync(snapshot with { EventId = Guid.NewGuid(), Version = 4, IsActive = false, IsDeleted = true });
        Check(!(await service.Detail(approved.Id, default)).IsSelectable && (await service.Detail(approved.Id, default)).Currency.State.SourceVersion == 4 && (await service.Detail(approved.Id, default)).AmountPerHour == 12.5m, "Currency tombstone invalidates eligibility without rewriting approved economics");
        await currencyHandler.HandleAsync(snapshot with { EventId = Guid.NewGuid(), Version = 3 });
        Check((await service.Detail(approved.Id, default)).Currency.State.Status == "Inactive", "Old currency replay cannot resurrect retirement");
        await currencyHandler.HandleAsync(snapshot with { EventId = Guid.NewGuid(), Version = 5 });
        var denied = new ManufacturingCostRateService(store, new TestScope { TenantId = scope.TenantId, CompanyId = scope.CompanyId, DeniedPermission = ManufacturingCatalogService.ActivatePermission }, catalogs);
        await Expect(403, () => denied.Approve(conflict.Id, Http(conflict.Version), default), "Separate approval permission is enforced");
        var wrongCompany = new ManufacturingCostRateService(store, new TestScope { TenantId = scope.TenantId, CompanyId = Guid.NewGuid() }, catalogs);
        await Expect(404, () => wrongCompany.Detail(approved.Id, default), "Rate detail hides wrong-company identities");
        Check((await wrongCompany.Hydrate([approved.Id], default)).Count == 0, "Rate hydration remains owner/scoped and bounded");
        var rowsBefore = await db.Set<ManufacturingCostRate>().CountAsync(); eventsBefore = await db.Set<OutboxRow>().CountAsync();
        store.ThrowPublish = true;
        try { await service.Save(null, new() { TargetKind = "ResourceGroup", TargetId = groupId, RateKind = "Overhead", CurrencyId = currencyId, AmountPerHour = 10, EffectiveFrom = new(2026, 1, 1) }, Http(), default); throw new Exception("Expected publisher failure"); } catch (InvalidOperationException) { }
        finally { store.ThrowPublish = false; }
        Check(await db.Set<ManufacturingCostRate>().CountAsync() == rowsBefore && await db.Set<OutboxRow>().CountAsync() == eventsBefore, "Cost-rate writes and full snapshot outbox roll back together");
        var machine = await catalogs.Save<Resource>(null, new() { Code = "RATE-MACHINE", Name = "Rate machine", SiteId = siteId, UomId = uomId, Resource = new(PrimaryResourceGroupId: groupId) }, Http(), default);
        var legacy = await db.Set<Resource>().SingleAsync(x => x.Id == machine.Id); legacy.HourlyCostRate = 987m; await db.SaveChangesAsync(); // Disposable existing-data compatibility fixture only.
        var explicitRate = await service.Save(null, new() { TargetKind = "Resource", TargetId = machine.Id, RateKind = "Machine", CurrencyId = currencyId, AmountPerHour = 2, EffectiveFrom = new(2026, 1, 1) }, Http(), default);
        explicitRate = await service.Approve(explicitRate.Id, Http(explicitRate.Version), default);
        Check(explicitRate.AmountPerHour == 2 && (await db.Set<Resource>().SingleAsync(x => x.Id == machine.Id)).HourlyCostRate == 987m, "Explicit rate authority neither reads fallback nor writes legacy HourlyCostRate");
        var center = await catalogs.Detail<WorkCenter>(centerId, default); await catalogs.Deactivate<WorkCenter>(centerId, Http(center.Version), default);
        Check(!(await service.Detail(approved.Id, default)).IsSelectable && (await service.Detail(approved.Id, default)).Target.Version == center.Version + 1, "Inactive target invalidates rate choices with observed local target version");
        var archived = await service.Archive(approved.Id, Http(approved.Version), default);
        Check(archived.Status == "Archived" && !archived.IsActive && archived.AmountPerHour == 12.5m && archived.Version == 3 && (await service.Hydrate([archived.Id], default)).Single().Status == "Archived", "Archive preserves immutable rate definition and hydrates versioned tombstone");
        eventsBefore = await db.Set<OutboxRow>().CountAsync(); var sourceVersion = archived.Version;
        var exported = await service.Export(1, 100, default);
        Check(exported == await db.Set<ManufacturingCostRate>().CountAsync() && await db.Set<OutboxRow>().CountAsync() == eventsBefore + exported && (await service.Detail(archived.Id, default)).Version == sourceVersion, "Bounded owner rate bootstrap republishes all statuses with unchanged source versions");
        Check(archived.Approval is { } approval && approval.CurrencyVersion == 2 && approval.ApprovedBy == scope.UserId && approval.CompanyVersion == 1 && approval.TargetVersion == 1, "Immutable approval audit retains actor and validated source versions after archival/reference changes");
        Check((await service.Search(new() { Search = "rate machine" }, true, default)).Items.Any(x => x.Id == explicitRate.Id), "Case-insensitive target search translates to relational owner-only query");
        var maximumDate = await service.Save(null, new() { TargetKind = "ResourceGroup", TargetId = groupId, RateKind = "Overhead", CurrencyId = currencyId, AmountPerHour = 1, EffectiveFrom = DateOnly.MaxValue }, Http(), default);
        maximumDate = await service.Approve(maximumDate.Id, Http(maximumDate.Version), default);
        var maximumConflict = await service.Save(null, new() { TargetKind = "ResourceGroup", TargetId = groupId, RateKind = "Overhead", CurrencyId = currencyId, AmountPerHour = 2, EffectiveFrom = DateOnly.MaxValue }, Http(), default);
        await Expect(422, () => service.Approve(maximumConflict.Id, Http(maximumConflict.Version), default), "Null end remains truly unbounded at DateOnly.MaxValue; no sentinel overlap gap");
        db.ChangeTracker.Clear();
        await using var competing = new CatalogDb(new DbContextOptionsBuilder<CatalogDb>().UseSqlite(db.Database.GetDbConnection()).Options);
        var firstGuard = await db.Set<ManufacturingCostRateGuard>().FirstAsync(x => x.TargetKind == "WorkCenter" && x.TargetId == centerId && x.RateKind == "Labor");
        var staleGuard = await competing.Set<ManufacturingCostRateGuard>().SingleAsync(x => x.Id == firstGuard.Id);
        firstGuard.Version++; await db.SaveChangesAsync(); staleGuard.Version++;
        bool guardRejected = false;
        try { await competing.SaveChangesAsync(); } catch (DbUpdateConcurrencyException) { guardRejected = true; }
        Check(guardRejected, "Tuple guard concurrency token rejects a stale competing relational write");
        db.ChangeTracker.Clear();
        bool tamperingRejected = false;
        try { System.Text.Json.JsonSerializer.Deserialize<CostRateWrite>("{\"Status\":\"Approved\",\"AmountPerHour\":0}"); } catch (System.Text.Json.JsonException) { tamperingRejected = true; }
        Check(tamperingRejected, "Unknown/status/audit mutation fields are rejected by strict cost-rate request contract");
        bool absentAmountRejected = false;
        try { System.Text.Json.JsonSerializer.Deserialize<CostRateWrite>("{}"); } catch (System.Text.Json.JsonException) { absentAmountRejected = true; }
        Check(absentAmountRejected, "Omitted amount is rejected, never silently interpreted as an explicit free rate");
        Check(!(await service.Validate(Copy(explicitRate), explicitRate.Id, default)).Validation.IsReady, "Approved-version update dry-run reports immutability instead of fake editable readiness");
    }
    private static CostRateWrite Copy(CostRateView r, DateOnly? from = null, bool openEnd = false, decimal? amount = null) => new() { TargetKind = r.TargetKind, TargetId = r.TargetId, RateKind = r.RateKind, CurrencyId = r.CurrencyId, AmountPerHour = amount ?? r.AmountPerHour, EffectiveFrom = from ?? r.EffectiveFrom, EffectiveTo = openEnd ? null : r.EffectiveTo };
    private static DefaultHttpContext Http(long? version = null) { var c = new DefaultHttpContext(); if (version.HasValue) c.Request.Headers.IfMatch = "\"" + version + "\""; return c; }
    private static void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL: " + label); TestCounters.Count++; Console.WriteLine("PASS: " + label); }
    private static async Task Expect(int status, Func<Task> work, string label) { try { await work(); } catch (ApiException e) when (e.Status == status) { TestCounters.Count++; Console.WriteLine("PASS: " + label); return; } throw new Exception("FAIL: " + label); }
}
