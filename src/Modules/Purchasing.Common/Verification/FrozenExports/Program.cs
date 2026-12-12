using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Purchasing.Common;
using OberstoneERP.Modules.Purchasing.Common.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Setup;

var assertions = 0;
void Check(bool value, string reason) { if (!value) throw new Exception(reason); assertions++; }
async Task Reject(Func<Task> action) { try { await action(); } catch (InvalidOperationException) { assertions++; return; } throw new Exception("Expected fail-closed source error"); }
using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
await using var db = new ExportDb(new DbContextOptionsBuilder<ExportDb>().UseSqlite(connection).Options);
await db.Database.EnsureCreatedAsync();
var tenant = Guid.NewGuid(); var otherTenant = Guid.NewGuid(); var company = Guid.NewGuid(); var otherCompany = Guid.NewGuid();
var audit = new DateTimeOffset(2025, 2, 3, 4, 5, 6, TimeSpan.FromHours(3));
var suppliers = Enumerable.Range(0, 205).Select(i => new SupplySupplier { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = i % 2 == 0 ? company : otherCompany, Code = "S" + i, Name = "Supplier " + i, Version = i + 3, CreatedAt = audit, ModifiedAt = i % 2 == 0 ? audit.AddDays(1) : default, Status = i % 3 == 0 ? "Archived" : i % 3 == 1 ? "Approved" : "Draft", IsActive = i % 3 == 1, IsDeleted = i % 3 == 0 }).ToArray();
db.AddRange(suppliers); db.Add(new SupplySupplier { Id = Guid.NewGuid(), TenantId = otherTenant, CompanyId = company, Code = "FOREIGN", Name = "Foreign", Version = 2, CreatedAt = audit });
var quote = new SupplierService { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = suppliers[0].CompanyId, SupplierId = suppliers[0].Id, Code = "QUOTE", Name = "Historical quote", Version = 92, CreatedAt = audit, ModifiedAt = audit.AddDays(4), Status = "Archived", IsActive = false, IsDeleted = true, ServiceType = SupplierServiceType.SubcontractOperation, CurrencyId = Guid.NewGuid(), ServiceUomId = Guid.NewGuid(), UnitPrice = 17.123456m, EffectiveFrom = new(2024, 1, 1), EffectiveTo = new(2025, 1, 1) };
db.Add(quote);
var workCenters = Enumerable.Range(0, 205).Select(i => new WorkCenter { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = i % 2 == 0 ? company : otherCompany, Code = "W" + i, Name = "Work " + i, Version = i + 4, CreatedAt = audit.UtcDateTime, ModifiedAt = i % 2 == 0 ? audit.AddDays(2).UtcDateTime : null, IsActive = i % 3 == 1, IsDeleted = i % 3 == 0, DefaultQueueTimeHours = 2.25m }).ToArray();
db.AddRange(workCenters); db.Add(new WorkCenter { Id = Guid.NewGuid(), TenantId = otherTenant, CompanyId = company, Code = "FOREIGN", Name = "Foreign", Version = 4 });
var calendar = new ManufacturingCalendar { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = otherCompany, Code = "CAL", Name = "Calendar", Version = 7, CreatedAt = audit.UtcDateTime, IsActive = false, IsDeleted = true };
db.Add(calendar);
db.AddRange(Enumerable.Range(0, 105).Select(i => new Shift { Id = Guid.NewGuid(), TenantId = tenant, ManufacturingCalendarId = calendar.Id, Code = "SHIFT" + i, Name = "Shift", Version = 1, CreatedAt = audit.UtcDateTime, StartTime = new(8, 0), EndTime = new(17, 0), DaysOfWeek = "Monday", IsActive = i % 2 == 0 }));
db.Add(new Shift { Id = Guid.NewGuid(), TenantId = otherTenant, ManufacturingCalendarId = calendar.Id, Code = "FOREIGN", Name = "Foreign" });
var resource = new Resource { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Code = "RESOURCE", Name = "Resource", Version = 10, CreatedAt = audit.UtcDateTime, DailyCapacity = 12.345m, EfficiencyFactor = 0.75m, UtilizationTarget = 0.5m, ConcurrentOperations = 3, UomId = Guid.NewGuid(), PrimaryResourceGroupId = Guid.NewGuid() };
db.Add(resource); db.Add(new ResourceGroup { Id = resource.PrimaryResourceGroupId!.Value, TenantId = tenant, CompanyId = company, Code = "GROUP", Name = "Group", CreatedAt = audit.UtcDateTime });
db.Add(new Capability { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = otherCompany, Code = "CAP", Name = "Capability", Version = 3, CreatedAt = audit.UtcDateTime });
db.Add(new OperationMaster { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Code = "OP", Name = "Operation", Version = 5, CreatedAt = audit.UtcDateTime, DefaultRunTimePerUnitHours = 0.123m });
var rate = new ManufacturingCostRate { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Version = 81, CreatedAt = audit, ModifiedAt = audit.AddDays(3), TargetKind = "Resource", TargetId = resource.Id, RateKind = "Labor", CurrencyId = quote.CurrencyId, AmountPerHour = 31.123456m, EffectiveFrom = new(2024, 1, 1), EffectiveTo = new(2025, 1, 1), Status = "Archived", IsActive = false, ApprovedTargetVersion = 10, ApprovedCurrencyVersion = 6 };
db.Add(rate); await db.SaveChangesAsync();
var before = JsonSerializer.Serialize(new { suppliers, quote, workCenters, calendar, resource, rate }); db.ChangeTracker.Clear();
var pStore = new ReadStore<PurchasingCommonModule>(db); var mStore = new ReadStore<ManufacturingCommonModule>(db);
var purchasing = new PurchasingFrozenReferenceExporter(pStore); var manufacturing = new ManufacturingFrozenReferenceExporter(mStore);
FrozenExportRequest Request(string owner, int size = 100) => new(Guid.NewGuid(), Guid.NewGuid(), tenant, owner, Guid.NewGuid(), 1, size);
var pWriter = new Writer(); await purchasing.ExportAsync(Request(purchasing.Owner), pWriter, default);
Check(pWriter.Facts.Count == 206, "All >100 purchasing masters plus quote without event log");
Check(pWriter.Facts.Select(x => x.Key).Distinct().Count() == 206, "Stable keyset no duplicates");
var supplierFacts = pWriter.Facts.Select(x => x.Fact).OfType<SupplierReferenceChangedV1>().ToArray();
Check(supplierFacts.Any(x => x.CompanyId == company) && supplierFacts.Any(x => x.CompanyId == otherCompany), "All company authority");
Check(supplierFacts.All(x => x.TenantId == tenant && x.EventId == Guid.Empty), "Tenant and placeholder identity");
Check(supplierFacts.Any(x => x.IsDeleted) && supplierFacts.Any(x => x.Status == "Draft"), "Tombstones and draft retained");
var q = pWriter.Facts.Select(x => x.Fact).OfType<SupplierServiceReferenceChangedV1>().Single();
Check(q.UnitPrice == quote.UnitPrice && q.Version == 92 && q.ServiceType == quote.ServiceType && q.CurrencyId == quote.CurrencyId && q.ServiceUomId == quote.ServiceUomId && q.EffectiveTo == quote.EffectiveTo && q.PricingBasis == "UnitService", "Exact authoritative economic quote");
Check(q.Timestamp == quote.ModifiedAt.ToUniversalTime() && q.Timestamp.Offset == TimeSpan.Zero, "Audit UTC, not now");
var mWriter = new Writer(); await manufacturing.ExportAsync(Request(manufacturing.Owner, 37), mWriter, default);
Check(mWriter.Facts.Count == 211, "All 6 manufacturing master streams and actual rate");
Check(mWriter.Facts.Select(x => x.Key).Distinct().Count() == 211, "Mfg keyset unique");
var facts = mWriter.Facts.Select(x => x.Fact).OfType<ManufacturingReferenceChangedV1>().ToArray();
Check(facts.Select(x => x.Kind).Distinct().Count() == 6, "Closed all catalog kinds");
Check(facts.All(x => x.TenantId == tenant && x.EventId == Guid.Empty), "Mfg scope");
var cal = facts.Single(x => x.Id == calendar.Id);
Check(cal.IsDeleted && !cal.IsActive && cal.Shifts.Count == 105 && cal.Shifts.Any(x => !x.IsActive), "Complete bounded child pages; retained inactive calendar");
var r = facts.Single(x => x.Id == resource.Id);
Check(r.Version == 10 && r.DailyCapacity == resource.DailyCapacity && r.UomId == resource.UomId && r.PrimaryResourceGroupId == resource.PrimaryResourceGroupId && r.EfficiencyFactor == resource.EfficiencyFactor, "Real resource economics/IDs");
var rf = mWriter.Facts.Select(x => x.Fact).OfType<ManufacturingCostRateChangedV1>().Single();
Check(rf.Version == 81 && rf.AmountPerHour == rate.AmountPerHour && rf.Status == "Archived" && !rf.IsActive && rf.EffectiveTo == rate.EffectiveTo && rf.TargetId == resource.Id, "Rate pinned economics independent original version");
Check(db.ChangeTracker.Entries().Count() == 0 && pStore.Writes == 0 && mStore.Writes == 0, "No business tracking/save/publication");
Check(before == JsonSerializer.Serialize(new { suppliers, quote, workCenters, calendar, resource, rate }), "Source instances untouched");
Check((await db.Set<SupplySupplier>().SingleAsync(x => x.Id == suppliers[0].Id)).Version == suppliers[0].Version, "Persistent source version unchanged"); db.ChangeTracker.Clear();
await Reject(() => purchasing.ExportAsync(Request("wrong"), new Writer(), default));
await Reject(() => manufacturing.ExportAsync(Request(manufacturing.Owner, 101), new Writer(), default));
using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
try { await manufacturing.ExportAsync(Request(manufacturing.Owner), new Writer(), cancelled.Token); throw new Exception("Cancellation ignored"); } catch (OperationCanceledException) { assertions++; }
var unknown = await db.Set<SupplySupplier>().SingleAsync(x => x.Id == suppliers[0].Id); unknown.Version = 0; await db.SaveChangesAsync(); db.ChangeTracker.Clear();
await Reject(() => purchasing.ExportAsync(Request(purchasing.Owner), new Writer(), default));
var registry = new ServiceCollection().AddPurchasingCommonSetup().AddManufacturingCommonSetup();
Check(registry.Count(x => x.ServiceType == typeof(IFrozenReferenceExporter)) == 2, "Owner-only real exporter registrations");
Check(purchasing.ContractTypes.Count == 2 && manufacturing.ContractTypes.Count == 2, "Explicit producer contract whitelist");
Console.WriteLine($"Frozen exporter verification: {assertions} assertions passed; SQLite disposable only.");

sealed class Writer : IFrozenReferenceWriter
{
    public List<(IIntegrationEvent Fact, string Key, long Version)> Facts { get; } = [];
    public Task WriteAsync(IIntegrationEvent fact, string key, long version, CancellationToken ct) { ct.ThrowIfCancellationRequested(); Facts.Add((fact, key, version)); return Task.CompletedTask; }
}
sealed class ReadStore<T>(DbContext db) : IModuleStore<T> where T : class
{
    public int Writes { get; private set; }
    public IQueryable<TEntity> Query<TEntity>() where TEntity : class => db.Set<TEntity>();
    public void Add<TEntity>(TEntity entity) where TEntity : class { Writes++; throw new Exception("Mutation forbidden"); }
    public void Remove<TEntity>(TEntity entity) where TEntity : class { Writes++; throw new Exception("Mutation forbidden"); }
    public Task<TResult> WriteAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default) { Writes++; throw new Exception("Write transaction forbidden"); }
    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default) { Writes++; throw new Exception("Publication forbidden"); }
    public Task SaveChangesAsync(CancellationToken ct = default) { Writes++; throw new Exception("Save forbidden"); }
}
sealed class ExportDb(DbContextOptions<ExportDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.AddPurchasingCommonSetupEntities(); b.AddManufacturingCommonSetupEntities();
        Map<ManufacturingCalendar>(b); Map<WorkCenter>(b); Map<Resource>(b); Map<ResourceGroup>(b); Map<Capability>(b); Map<OperationMaster>(b); Map<Shift>(b); Map<CalendarException>(b); Map<ResourceCalendarAssignment>(b); Map<ResourceCapability>(b); Map<ResourceGroupAssignment>(b);
    }
    private static void Map<T>(ModelBuilder b) where T : BaseEntity
    {
        var entity = b.Entity<T>(); entity.HasKey(x => x.Id); entity.Property(x => x.Id).ValueGeneratedNever();
        foreach (var p in typeof(T).GetProperties().Where(p => p.PropertyType != typeof(string) && p.PropertyType != typeof(byte[]) && !p.PropertyType.IsValueType)) entity.Ignore(p.Name);
    }
}
