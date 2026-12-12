using System.Data.Common;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

SQLitePCL.Batteries_V2.Init();
await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var commands = new ReadCommands();
await using var db = new SourceDb(new DbContextOptionsBuilder<SourceDb>().UseSqlite(connection).AddInterceptors(commands).Options);
await db.Database.EnsureCreatedAsync();
var tenant = Guid.NewGuid(); var foreignTenant = Guid.NewGuid();
var companies = new[] { Guid.NewGuid(), Guid.NewGuid() };
var date = new DateTime(2025, 2, 3, 4, 5, 6, DateTimeKind.Utc);
for (var i = 0; i < 1027; i++)
{
    var deleted = i % 11 == 0;
    db.Add(new CostCenter { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = companies[i % 2], Code = $"C{i:D3}", Name = $"Center {i}",
        Version = i == 0 ? (long)int.MaxValue + 6 : i + 2, CreatedAt = date, ModifiedAt = date.AddDays(1), IsDeleted = deleted,
        DeletedAt = deleted ? date.AddDays(2) : null, IsActive = i % 3 != 0, AllowPosting = i % 5 != 0,
        ValidFrom = date.Date, ValidTo = date.Date.AddYears(1), SiteId = Guid.NewGuid() });
    if (i >= 127) continue;
    db.Add(new ProfitCenter { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = companies[i % 2], Code = $"P{i:D3}", Name = $"Profit {i}",
        Version = i + 7, CreatedAt = date, ModifiedAt = date.AddDays(1), IsDeleted = deleted,
        DeletedAt = deleted ? date.AddDays(2) : null, IsActive = i % 3 != 0, AllowPosting = i % 5 != 0,
        ValidFrom = date.Date, ValidTo = date.Date.AddYears(1) });
    db.Add(new InternalOrder { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = companies[i % 2], OrderNumber = $"O{i:D3}", Name = $"Order {i}",
        Version = i + 11, CreatedAt = date, ModifiedAt = date.AddDays(1), IsDeleted = deleted,
        DeletedAt = deleted ? date.AddDays(2) : null, IsActive = i % 3 != 0, AllowPosting = i % 5 != 0,
        PlannedStartDate = date.Date, PlannedEndDate = date.Date.AddYears(1), Status = i % 2 == 0 ? InternalOrderStatus.Released : InternalOrderStatus.Locked,
        CurrencyId = Guid.NewGuid(), SiteId = Guid.NewGuid() });
}
// No event log, outbox or consumer projection rows exist: every fact must originate in masters.
db.Add(new CostCenter { Id = Guid.NewGuid(), TenantId = foreignTenant, CompanyId = Guid.NewGuid(), Code = "FOREIGN", Name = "Foreign", CreatedAt = date });
db.Add(new ProfitCenter { Id = Guid.NewGuid(), TenantId = foreignTenant, CompanyId = Guid.NewGuid(), Code = "FOREIGN", Name = "Foreign", CreatedAt = date });
db.Add(new InternalOrder { Id = Guid.NewGuid(), TenantId = foreignTenant, CompanyId = Guid.NewGuid(), OrderNumber = "FOREIGN", Name = "Foreign", CreatedAt = date });
var childCost = db.Set<CostCenter>().Local.Single(x => x.Code == "C002");
childCost.ParentCostCenterId = db.Set<CostCenter>().Local.Single(x => x.Code == "C004").Id;
var childProfit = db.Set<ProfitCenter>().Local.Single(x => x.Code == "P002");
childProfit.ParentProfitCenterId = db.Set<ProfitCenter>().Local.Single(x => x.Code == "P004").Id;
await db.SaveChangesAsync(); db.ChangeTracker.Clear();
var store = new SourceStore(db);
var exporter = new ControllingFrozenReferenceExporter(store);
var request = new FrozenExportRequest(Guid.NewGuid(), Guid.NewGuid(), tenant, exporter.Owner, Guid.NewGuid(), 1, 17);
int assertions = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception(label); assertions++; Console.WriteLine("PASS " + label); }
async Task Reject(Func<Task> action, string label) { try { await action(); } catch (InvalidOperationException e) when (e.Message.StartsWith("FrozenSourceUnknown:")) { Check(true, label); return; } throw new Exception("Missing rejection: " + label); }
var registrations = new ServiceCollection().AddControllingSetup();
Check(registrations.Any(x => x.ServiceType == typeof(IFrozenReferenceExporter) && x.ImplementationType == typeof(ControllingFrozenReferenceExporter)), "actual shared exporter registered");
Check(exporter.Owner == "Finance.Controlling" && exporter.ContractTypes.SequenceEqual(new[] { typeof(DimensionReferenceChangedV1) }), "explicit producer contract whitelist");
var before = await Snapshot(); commands.Reset();
var writer = new Capture();
await exporter.ExportAsync(request, writer, default);
Check(writer.Rows.Count == 1281, "all >100 masters per kind and >1000 cost centers exported, no live bootstrap truncation");
Check(writer.Rows.All(x => x.Fact is DimensionReferenceChangedV1 && x.Fact.EventId == Guid.Empty), "correct source DTO and root-owned placeholder event identity");
var facts = writer.Rows.Select(x => (DimensionReferenceChangedV1)x.Fact).ToArray();
Check(facts.All(x => x.TenantId == tenant) && facts.Select(x => x.CompanyId).Distinct().Count() == 2, "all tenant companies included and foreign tenant hidden");
Check(writer.Rows.Select(x => x.Key).Distinct().Count() == 1281 && writer.Rows.All(x => x.Version == ((DimensionReferenceChangedV1)x.Fact).Version), "stable kind/GUID source keys and exact source versions");
Check(facts.Count(x => x.ParentId.HasValue) == 2, "non-null same-owner hierarchical source IDs preserved");
Check(facts.All(x => !x.IsDeleted || !x.IsActive), "definition activity never revives a tombstone; not proof of upstream readiness");
Check(facts.Any(x => x.Version > int.MaxValue), "positive long source version never narrowed");
Check(facts.Any(x => x.IsDeleted) && facts.Any(x => !x.IsDeleted && !x.IsActive) && facts.Any(x => !x.IsDeleted && x.IsActive), "tombstones, inactive and eligible authoritative masters retained");
Check(commands.Limits.Count >= 77 && commands.Limits.All(x => x is > 0 and <= 17), "each source query bounded by requested chunk size");
Check(store.QueriedTypes.All(x => x == typeof(CostCenter) || x == typeof(ProfitCenter) || x == typeof(InternalOrder)), "no consumer projections or foreign-owner catalog queried");
foreach (var fact in facts)
{
    BaseEntity source = fact.Kind switch {
        "CostCenter" => await db.Set<CostCenter>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == fact.Id),
        "ProfitCenter" => await db.Set<ProfitCenter>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == fact.Id),
        _ => await db.Set<InternalOrder>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == fact.Id)
    };
    var expectedStamp = source.DeletedAt ?? source.ModifiedAt ?? source.CreatedAt;
    if (fact.Timestamp.UtcDateTime != expectedStamp || fact.Timestamp.Offset != TimeSpan.Zero || fact.Version != source.Version)
        throw new Exception("Invented timestamp/version");
    var expected = source switch {
        CostCenter c => (c.Code, c.Name, c.IsActive && c.AllowPosting && !c.IsDeleted, c.ParentCostCenterId),
        ProfitCenter p => (p.Code, p.Name, p.IsActive && p.AllowPosting && !p.IsDeleted, p.ParentProfitCenterId),
        InternalOrder o => (o.OrderNumber, o.Name, o.IsActive && o.AllowPosting && !o.IsDeleted, (Guid?)null),
        _ => throw new Exception("Unexpected source")
    };
    if (fact.Code != expected.Item1 || fact.Name != expected.Item2 || fact.IsActive != expected.Item3 || fact.ParentId != expected.Item4 || fact.IsDeleted != source.IsDeleted || fact.EffectiveFrom != DateOnly.FromDateTime(date) || fact.EffectiveTo != DateOnly.FromDateTime(date.AddYears(1)))
        throw new Exception("Source DTO mismatch");
}
Check(true, "every exact code/name/activity/parent/date/tombstone and UTC audit timestamp matches its master");
Check(before == await Snapshot() && store.Writes == 0 && !db.ChangeTracker.HasChanges(), "no master/audit/version/outbox changes, no write/save/publish called");
var second = new Capture(); await exporter.ExportAsync(request with { ChunkSize = 100 }, second, default);
Check(writer.Rows.Select(x => (x.Key, x.Version, JsonSerializer.Serialize(x.Fact, x.Fact.GetType()))).SequenceEqual(second.Rows.Select(x => (x.Key, x.Version, JsonSerializer.Serialize(x.Fact, x.Fact.GetType())))), "page size independent deterministic frozen source order/payload");
foreach (var size in new[] { 0, 101 }) await Reject(() => exporter.ExportAsync(request with { ChunkSize = size }, new Capture(), default), "invalid chunk bound rejected " + size);
await Reject(() => exporter.ExportAsync(request with { Owner = "Finance.Other" }, new Capture(), default), "wrong owner rejected");
await Reject(() => exporter.ExportAsync(request with { TenantId = Guid.Empty }, new Capture(), default), "empty tenant rejected");
await Reject(() => exporter.ExportAsync(request with { ClaimNumber = 0 }, new Capture(), default), "untrusted claim rejected");
using (var cancel = new CancellationTokenSource())
{
    cancel.Cancel(); var sink = new Capture();
    try { await exporter.ExportAsync(request, sink, cancel.Token); throw new Exception("Missing cancellation"); }
    catch (OperationCanceledException) { Check(sink.Rows.Count == 0, "pre-cancelled export emits no facts"); }
}
using (var cancel = new CancellationTokenSource())
{
    var sink = new Capture(() => cancel.Cancel());
    try { await exporter.ExportAsync(request, sink, cancel.Token); throw new Exception("Missing mid-page cancellation"); }
    catch (OperationCanceledException) { Check(sink.Rows.Count == 1, "cancellation checked before every fact"); }
}
var unknown = await db.Set<CostCenter>().IgnoreQueryFilters().FirstAsync(x => x.TenantId == tenant);
var savedVersion = unknown.Version;
await db.Set<CostCenter>().Where(x => x.Id == unknown.Id).IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(x => x.Version, 0L));
db.ChangeTracker.Clear();
await Reject(() => exporter.ExportAsync(request, new Capture(), default), "zero source version rejected, never backfilled by exporter");
await db.Set<CostCenter>().IgnoreQueryFilters().Where(x => x.Id == unknown.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Version, savedVersion).SetProperty(x => x.CreatedAt, default(DateTime)).SetProperty(x => x.ModifiedAt, (DateTime?)null).SetProperty(x => x.DeletedAt, (DateTime?)null));
await Reject(() => exporter.ExportAsync(request, new Capture(), default), "unknown authoritative audit timestamp rejected");
Check(store.Writes == 0, "rejections never write/publish/invalidate");
Console.WriteLine($"Frozen controlling verification: {assertions} assertions passed; disposable SQLite only.");
await DerivedVerification.RunAsync();
await EqualVersionVerification.RunAsync();
await CanonicalVerification.RunAsync();
await StorageAuditPrecisionVerification.RunAsync();

async Task<string> Snapshot() => JsonSerializer.Serialize(new {
    Costs = await db.Set<CostCenter>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.CreatedAt, x.ModifiedAt, x.DeletedAt, x.IsDeleted }).ToArrayAsync(),
    Profits = await db.Set<ProfitCenter>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.CreatedAt, x.ModifiedAt, x.DeletedAt, x.IsDeleted }).ToArrayAsync(),
    Orders = await db.Set<InternalOrder>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.CreatedAt, x.ModifiedAt, x.DeletedAt, x.IsDeleted }).ToArrayAsync()
});
sealed class SourceDb(DbContextOptions<SourceDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.ApplyConfiguration(new CostCenterConfiguration()); m.ApplyConfiguration(new ProfitCenterConfiguration()); m.ApplyConfiguration(new InternalOrderConfiguration());
        m.Entity<CostCenter>().HasQueryFilter(x => !x.IsDeleted); m.Entity<ProfitCenter>().HasQueryFilter(x => !x.IsDeleted); m.Entity<InternalOrder>().HasQueryFilter(x => !x.IsDeleted);
    }
}
sealed class SourceStore(SourceDb db) : IModuleStore<FinanceControllingModule>
{
    public int Writes { get; private set; }
    public List<Type> QueriedTypes { get; } = [];
    public IQueryable<T> Query<T>() where T : class { QueriedTypes.Add(typeof(T)); if (typeof(T) != typeof(CostCenter) && typeof(T) != typeof(ProfitCenter) && typeof(T) != typeof(InternalOrder)) throw new Exception("Projection/foreign source queried"); return db.Set<T>(); }
    public void Add<T>(T e) where T : class { Writes++; throw new Exception("Source-only export"); }
    public void Remove<T>(T e) where T : class { Writes++; throw new Exception("Source-only export"); }
    public Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> f, CancellationToken ct = default) { Writes++; throw new Exception("Source-only export"); }
    public Task SaveChangesAsync(CancellationToken ct = default) { Writes++; throw new Exception("Source-only export"); }
    public Task PublishAsync(IIntegrationEvent e, CancellationToken ct = default) { Writes++; throw new Exception("Source-only export"); }
}
sealed class Capture(Action? onWrite = null) : IFrozenReferenceWriter
{
    public List<(IIntegrationEvent Fact, string Key, long Version)> Rows { get; } = [];
    public Task WriteAsync(IIntegrationEvent fact, string stableSourceKey, long sourceVersion, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); Rows.Add((fact, stableSourceKey, sourceVersion)); onWrite?.Invoke(); return Task.CompletedTask; }
}
sealed class ReadCommands : DbCommandInterceptor
{
    public List<int> Limits { get; } = [];
    public void Reset() => Limits.Clear();
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    {
        if (command.CommandText.Contains("LIMIT"))
        {
            var tail = command.CommandText[(command.CommandText.LastIndexOf("LIMIT", StringComparison.Ordinal) + 5)..].Trim().TrimEnd(';');
            var parameter = command.Parameters.Cast<DbParameter>().FirstOrDefault(x => x.ParameterName == tail);
            Limits.Add(parameter != null ? Convert.ToInt32(parameter.Value) : int.Parse(tail));
        }
        return ValueTask.FromResult(result);
    }
}
