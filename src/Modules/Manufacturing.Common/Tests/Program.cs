using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using OberstoneERP.Setup;

await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
await using var db = new CatalogDb(new DbContextOptionsBuilder<CatalogDb>().UseSqlite(connection).Options);
await db.Database.EnsureCreatedAsync(); // Disposable test-only connection, never an application DB.
var scope = new TestScope();
var store = new TestStore(db);
var service = new ManufacturingCatalogService(store, scope);
var scopeHandler = new ManufacturingScopeReferenceHandler(store);
var uomHandler = new ManufacturingUomReferenceHandler(store);
var site = Guid.NewGuid(); var uom = Guid.NewGuid();
await scopeHandler.HandleAsync(new() { EventId = Guid.NewGuid(), TenantId = scope.TenantId, CompanyId = scope.CompanyId, Id = scope.CompanyId, Version = 1, Kind = "Company", Code = "C", Name = "Company", IsActive = true });
await scopeHandler.HandleAsync(new() { EventId = Guid.NewGuid(), TenantId = scope.TenantId, CompanyId = scope.CompanyId, Id = site, Version = 1, Kind = "Site", Code = "S", Name = "Site", IsActive = true });
await uomHandler.HandleAsync(new() { EventId = Guid.NewGuid(), TenantId = scope.TenantId, CompanyId = Guid.Empty, Id = uom, Version = 2, Kind = "Uom", Code = "HOUR", Name = "Hour", IsActive = true });
await uomHandler.HandleAsync(new() { EventId = Guid.NewGuid(), TenantId = scope.TenantId, CompanyId = Guid.Empty, Id = uom, Version = 1, Kind = "Uom", Code = "OLD", Name = "Old", IsActive = false });
Check((await db.Set<ManufacturingUomReference>().SingleAsync()).Code == "HOUR", "Monotonic snapshot ignores stale event");
var group = await service.Save<ResourceGroup>(null, new() { Code = " cnc ", Name = "CNC", SiteId = site, UomId = uom }, Http(), default);
var capability = await service.Save<Capability>(null, new() { Code = "MILL", Name = "Milling" }, Http(), default);
var resource = await service.Save<Resource>(null, new() { Code = "CNC1", Name = "Machine", SiteId = site, UomId = uom, Resource = new(PrimaryResourceGroupId: group.Id, DailyCapacity: 8) }, Http(), default);
var wc = await service.Save<WorkCenter>(null, new() { Code = "WC", Name = "Work center", SiteId = site, WorkCenter = new(group.Id) }, Http(), default);
var operation = await service.Save<OperationMaster>(null, new() { Code = "OP", Name = "Operation", SiteId = site, OperationMaster = new(wc.Id, SetupTimeHours: 1, RunTimePerUnitHours: .01m) }, Http(), default);
var calendar = await service.Save<ManufacturingCalendar>(null, new() { Code = "CAL", Name = "Calendar", Calendar = new(new(8, 0), new(17, 0)) }, Http(), default);
Check(group.Values.Code == "CNC", "Codes normalized");
resource = await service.CapabilityAssignments(resource.Id, [new() { CapabilityId = capability.Id, ProficiencyLevel = .8m }], Http(resource.Version), default);
resource = await service.Memberships(resource.Id, [new() { ResourceGroupId = group.Id, IsPreferred = true }], Http(resource.Version), default);
Check(resource.Version == 3 && resource.Capabilities.Count == 1 && resource.GroupMemberships.Count == 1, "Children increment aggregate version");
var resourceOptions = await service.Search<Resource>(new() { WorkCenterId = wc.Id, CapabilityId = capability.Id }, true, default);
var capabilityOptions = await service.Search<Capability>(new() { WorkCenterId = wc.Id }, true, default);
Check(resourceOptions.Items.Count == 1 && capabilityOptions.Items.Count == 1, "Dependent resource/capability selectors translate on relational provider");
var operationOptions = await service.Search<OperationMaster>(new() { WorkCenterId = wc.Id }, true, default);
Check(operationOptions.Items.Count == 1, "Operation default work-center filter");
Check((await service.Search<ResourceGroup>(new(), true, default)).Items.Count == 1 && (await service.Search<WorkCenter>(new(), true, default)).Items.Count == 1, "All catalog-kind selectors translate without nonexistent optional properties");
var untouchedEvents = await db.Set<OutboxRow>().CountAsync();
Check((await service.Validate<ResourceGroup>(group.Values, default, group.Id)).IsReady && await db.Set<OutboxRow>().CountAsync() == untouchedEvents, "Existing dry-run validation excludes own code and never publishes");
await Expect(422, () => service.Memberships(resource.Id, [new() { ResourceGroupId = group.Id }], Http(resource.Version), default), "Same association requires existing stable child ID");
var unauthorized = new ManufacturingCatalogService(store, new TestScope { TenantId = scope.TenantId, CompanyId = scope.CompanyId, DeniedPermission = ManufacturingCatalogService.WritePermission });
await Expect(403, () => unauthorized.Save<Capability>(null, new() { Code = "DENIED", Name = "Forbidden" }, Http(), default), "Command permission checked before mutation");
var uomGone = new InventoryReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = scope.TenantId, CompanyId = Guid.Empty, Id = uom, Version = 3, Kind = "Uom", Code = "HOUR", Name = "Hour", IsActive = false, IsDeleted = true };
await uomHandler.HandleAsync(uomGone);
var ineligible = (await service.Search<Resource>(new(), true, default)).Items.Single();
Check(!ineligible.IsSelectable && ineligible.Reason == "ReferenceNotReady" && ineligible.References!.Any(x => x.Kind == "Uom" && x.State.SourceVersion == 3 && x.State.Status == "Inactive"), "Projection tombstones block selection with exact freshness evidence");
await uomHandler.HandleAsync(uomGone with { EventId = Guid.NewGuid(), Version = 2, IsActive = true, IsDeleted = false });
Check(!(await db.Set<ManufacturingUomReference>().SingleAsync()).IsActive, "Old replay cannot resurrect tombstoned UOM");
await uomHandler.HandleAsync(uomGone with { EventId = Guid.NewGuid(), Version = 4, IsActive = true, IsDeleted = false });
calendar = await service.Shifts(calendar.Id, [new() { Code = "NIGHT", Name = "Night", StartTime = new(22, 0), EndTime = new(6, 0), BreakDurationMinutes = 30, DaysOfWeek = "6" }], Http(calendar.Version), default);
Check(calendar.Shifts[0].NetWorkingMinutes == 450, "Overnight shift net minutes");
calendar = await service.CalendarAssignments(calendar.Id, [new() { TargetType = (int)CalendarAssignmentTarget.Resource, TargetId = resource.Id, EffectiveFrom = new(2026, 1, 1) }], Http(calendar.Version), default);
Check((await service.Search<ManufacturingCalendar>(new() { ResourceId = resource.Id }, true, default)).Items.Count == 1, "Calendar dependent selector");
var calendar2 = await service.Save<ManufacturingCalendar>(null, new() { Code = "CAL2", Name = "Second", Calendar = new(new(8, 0), new(17, 0)) }, Http(), default);
await Expect(422, () => service.CalendarAssignments(calendar2.Id, [new() { TargetType = (int)CalendarAssignmentTarget.Resource, TargetId = resource.Id, EffectiveFrom = new(2026, 6, 1), Priority = 0 }], Http(calendar2.Version), default), "Cross-calendar equal-priority effectivity overlap rejected");
await Expect(422, () => service.Shifts(calendar.Id, [new() { Code = "N", Name = "Night", StartTime = new(22, 0), EndTime = new(6, 0), DaysOfWeek = "6" }, new() { Code = "S", Name = "Sun", StartTime = new(5, 0), EndTime = new(9, 0), DaysOfWeek = "0" }], Http(calendar.Version), default), "Week-boundary overlap rejected");
await Expect(428, () => service.Save<Resource>(resource.Id, resource.Values, Http(), default), "Missing ETag rejected");
await Expect(412, () => service.Save<Resource>(resource.Id, resource.Values, Http(1), default), "Stale ETag rejected");
await Expect(409, () => service.Save<ResourceGroup>(null, new() { Code = "CNC", Name = "Duplicate", SiteId = site, UomId = uom }, Http(), default), "Duplicate code rejected");
var initialEvents = await db.Set<OutboxRow>().CountAsync();
store.ThrowPublish = true;
await ExpectException(() => service.Save<Capability>(null, new() { Code = "FAIL", Name = "Rollback" }, Http(), default));
store.ThrowPublish = false;
Check(!await db.Set<Capability>().AnyAsync(x => x.Code == "FAIL") && await db.Set<OutboxRow>().CountAsync() == initialEvents, "Business write and outbox rollback atomically");
resource = await service.Deactivate<Resource>(resource.Id, Http(resource.Version), default);
Check((await service.Search<Resource>(new(), true, default)).Items.Count == 0, "Inactive resource not selectable");
Check((await service.Hydrate<Resource>([resource.Id], default)).Single().Reason == "Inactive", "Inactive saved IDs hydrate");
var exportBefore = await db.Set<OutboxRow>().CountAsync();
await service.Export<Resource>(1, 100, default);
Check(await db.Set<OutboxRow>().CountAsync() == exportBefore + 1, "Owner bootstrap publishes inactive complete snapshot");
var wrongScope = new ManufacturingCatalogService(store, new TestScope { TenantId = scope.TenantId, CompanyId = Guid.NewGuid() });
await Expect(404, () => wrongScope.Detail<Resource>(resource.Id, default), "Wrong company detail hidden");
Check((await wrongScope.Hydrate<Resource>([resource.Id], default)).Count == 0, "Wrong company hydration hidden");
Check(!db.Model.GetEntityTypes().Any(x => x.ClrType.Assembly != typeof(Resource).Assembly && x.ClrType != typeof(OutboxRow)), "Owner model has no cross-owner navigation entity discovery");
await CostRateRegression.Run(db, scope, store, service, wc.Id, group.Id, site, uom);
Console.WriteLine($"PASS: {TestCounters.Count} manufacturing catalog/cost-rate relational assertions (SQLite disposable connection). Production providers remain parent integration gate.");

static DefaultHttpContext Http(long? version = null) { var c = new DefaultHttpContext(); if (version.HasValue) c.Request.Headers.IfMatch = "\"" + version + "\""; return c; }
static void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL: " + label); TestCounters.Count++; Console.WriteLine("PASS: " + label); }
static async Task Expect(int status, Func<Task> work, string label) { try { await work(); } catch (ApiException e) when (e.Status == status) { TestCounters.Count++; Console.WriteLine("PASS: " + label); return; } throw new Exception("FAIL: " + label); }
static async Task ExpectException(Func<Task> work) { try { await work(); } catch (InvalidOperationException) { return; } throw new Exception("Expected failed publisher"); }
static class TestCounters { public static int Count; }
sealed class TestScope : IRequestScope
{
    public Guid TenantId { get; init; } = Guid.NewGuid(); public Guid CompanyId { get; init; } = Guid.NewGuid(); public Guid UserId { get; init; } = Guid.NewGuid();
    public string? DeniedPermission { get; init; }
    public bool HasPermission(string permission) => permission != DeniedPermission;
}
sealed class OutboxRow { public Guid Id { get; set; } public string Json { get; set; } = ""; }
sealed class CatalogDb(DbContextOptions<CatalogDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.ApplyConfigurationsFromAssembly(typeof(Resource).Assembly); model.AddManufacturingCommonSetupEntities(); model.Entity<OutboxRow>().HasKey(x => x.Id);
    }
}
sealed class TestStore(CatalogDb db) : IModuleStore<ManufacturingCommonModule>
{
    private bool writing; public bool ThrowPublish { get; set; }
    public IQueryable<T> Query<T>() where T : class => db.Set<T>();
    public void Add<T>(T entity) where T : class => db.Add(entity);
    public void Remove<T>(T entity) where T : class => db.Remove(entity);
    public async Task<TResult> WriteAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default)
    {
        if (writing) throw new InvalidOperationException("Nested writes are not supported");
        await using var tx = await db.Database.BeginTransactionAsync(ct); writing = true;
        try { var result = await action(ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return result; }
        catch { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); throw; }
        finally { writing = false; }
    }
    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default)
    {
        if (!writing || ThrowPublish) throw new InvalidOperationException("Outbox publication denied");
        db.Add(new OutboxRow { Id = message.EventId, Json = System.Text.Json.JsonSerializer.Serialize(message, message.GetType()) }); return Task.CompletedTask;
    }
    public async Task SaveChangesAsync(CancellationToken ct = default) => await db.SaveChangesAsync(ct);
}
