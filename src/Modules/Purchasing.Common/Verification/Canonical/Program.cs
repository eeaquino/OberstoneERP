using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common;
using OberstoneERP.Modules.Purchasing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;

var checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
async Task Reject(Func<Task> action, string name) { try { await action(); } catch (InvalidOperationException) { checks++; return; } throw new Exception(name); }
var tenant = Guid.NewGuid(); var generation = Guid.NewGuid(); var operation = Guid.NewGuid();
var company = Guid.NewGuid(); var company2 = Guid.NewGuid(); var site = Guid.NewGuid();
var time = new DateTimeOffset(2025, 5, 6, 7, 8, 9, TimeSpan.Zero);
var facts = new Facts();
var companyFact = new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Id = company, Kind = "Company", Code = "C1", Name = "Company", IsActive = true, Version = 4, Timestamp = time };
facts.Add(companyFact, "Scope", 0);
facts.Add(companyFact with { EventId = Guid.NewGuid(), CompanyId = company2, Id = company2, Code = "C2" }, "Scope", 1);
facts.Add(companyFact with { EventId = Guid.NewGuid(), Id = site, Kind = "Site", Code = "SITE", TimeZoneId = "UTC" }, "Scope", 2);
facts.Add(companyFact with { EventId = Guid.NewGuid(), Id = site, CompanyId = company2, Kind = "Site", Code = "SITE2", TimeZoneId = "UTC" }, "Scope", 3);
var uoms = new List<InventoryReferenceChangedV1>();
for (var i = 0; i < 103; i++)
{
    var uom = new InventoryReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Uom", Code = "U" + i, Name = "Uom" + i, IsActive = i % 2 == 0, IsDeleted = i % 3 == 0, Version = 4, Timestamp = time, DecimalPlaces = 3, UomClass = 1 };
    uoms.Add(uom); facts.Add(uom, "Uom", i);
}
facts.Add(uoms[0] with { EventId = Guid.NewGuid(), Id = Guid.NewGuid(), CompanyId = company, Kind = "Warehouse" }, "Uom", 103);
var currency = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Currency", Code = "USD", Name = "Dollar", Symbol = "$", DecimalPlaces = 2, IsActive = true, Version = 4, Timestamp = time };
facts.Add(currency, "Currency", 0);
facts.Add(currency with { EventId = Guid.NewGuid(), Id = Guid.NewGuid(), Kind = "Other" }, "Currency", 1);
var derivedCurrency = currency with { EventId = Guid.NewGuid(), Code = "USD-D", Name = "Derived dollar", Symbol = "US$", IsActive = false, IsDeleted = true };
facts.Add(derivedCurrency, "Currency", 0, ProjectionFactOrigin.DerivedFrozen);
facts.Add(uoms[0] with { EventId = Guid.NewGuid(), Name = "Derived Uom", DecimalPlaces = 4, UomClass = 2 }, "Uom", 0, ProjectionFactOrigin.DerivedFrozen);
var deltaUom = uoms[0] with { EventId = Guid.NewGuid(), Version = 5, Code = "U-DELTA", Name = "Latest Uom", DecimalPlaces = 5, IsActive = false, IsDeleted = true, Timestamp = time.AddDays(1) };
facts.Add(deltaUom, "Uom", 1001, ProjectionFactOrigin.PostFreezeDelta);
facts.Add(deltaUom with { EventId = Guid.NewGuid(), Version = 3, Code = "STALE", IsActive = true, IsDeleted = false }, "Uom", 1002, ProjectionFactOrigin.PostFreezeDelta);
facts.Add(companyFact with { EventId = Guid.NewGuid(), Version = 5, Name = "Company delta", Timestamp = time.AddDays(1) }, "Scope", 1003, ProjectionFactOrigin.PostFreezeDelta);
ProjectionDatasetBinding Binding(string owner) => new(Guid.NewGuid(), operation, tenant, generation, new string('A', 64), 1005, owner, new string('B', 64), 3);
var purchasingBinding = Binding("Purchasing.Common"); var manufacturingBinding = Binding("Manufacturing.Common");
var purchasingDataset = new ProjectionFactDataset(purchasingBinding, PurchasingCommonExpectedProjectionBuilder.Sources, 1000, 17);
var manufacturingDataset = new ProjectionFactDataset(manufacturingBinding, ManufacturingCommonExpectedProjectionBuilder.Sources, 1000, 17);
var purchasingExpected = new PurchasingCommonExpectedProjectionBuilder(facts);
var manufacturingExpected = new ManufacturingCommonExpectedProjectionBuilder(facts);
var expectedPurchasing = await purchasingExpected.BuildAsync(purchasingDataset);
var expectedManufacturing = await manufacturingExpected.BuildAsync(manufacturingDataset);
Check(expectedPurchasing.RowCount == 106 && expectedManufacturing.RowCount == 108, "Independent recipes count only subscribed facets, globals once and both site-company identities");
Check(expectedPurchasing == await purchasingExpected.BuildAsync(purchasingDataset with { BatchSize = 100 }), "Expected Purchasing evidence ignores chunk size");
Check(expectedManufacturing == await manufacturingExpected.BuildAsync(manufacturingDataset with { BatchSize = 100 }), "Expected Manufacturing evidence ignores chunk size");
await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
var bounds = new Bounds(); await using var db = new OwnDb(new DbContextOptionsBuilder<OwnDb>().UseSqlite(connection).AddInterceptors(bounds).Options);
await db.Database.EnsureCreatedAsync(); // Test-only disposable connection; no application DB.
var purchaseStore = new Store<PurchasingCommonModule>(db, tenant, generation);
var manufacturingStore = new Store<ManufacturingCommonModule>(db, tenant, generation);
foreach (var entry in facts.Entries)
{
    var message = entry.Message;
    var messageCompany = (Guid)message.GetType().GetProperty("CompanyId")!.GetValue(message)!;
    var type = message.GetType();
    var publisher = type.Assembly.GetName().Name!;
    var import = entry.Origin == ProjectionFactOrigin.PostFreezeDelta ? null : new ProjectionImportProvenance(entry.SealId, publisher[..^10], entry.Position, message.EventId, type.FullName!, entry.Digest,
        entry.Origin == ProjectionFactOrigin.DerivedFrozen ? ProjectionImportKind.DerivedReconciliation : ProjectionImportKind.AuthoritativeFrozen);
    Stub Context(string owner) => new(new(owner, tenant, messageCompany, generation, ProjectionExecutionKind.StandbyReplay, operation, 3, false, import));
    purchaseStore.Company = manufacturingStore.Company = messageCompany;
    switch (message)
    {
        case ScopeReferenceChangedV1 m:
            await new PurchasingScopeReferenceHandler(purchaseStore, Context("Purchasing.Common")).HandleAsync(m);
            await new ManufacturingScopeReferenceHandler(manufacturingStore, Context("Manufacturing.Common")).HandleAsync(m); break;
        case InventoryReferenceChangedV1 m:
            await new PurchasingUomReferenceHandler(purchaseStore, Context("Purchasing.Common")).HandleAsync(m);
            await new ManufacturingUomReferenceHandler(manufacturingStore, Context("Manufacturing.Common")).HandleAsync(m); break;
        case BootstrapReferenceChangedV1 m:
            await new PurchasingCurrencyReferenceHandler(purchaseStore, Context("Purchasing.Common")).HandleAsync(m);
            await new ManufacturingCurrencyReferenceHandler(manufacturingStore, Context("Manufacturing.Common")).HandleAsync(m); break;
    }
}
ProjectionExecutionScope ReadScope(ProjectionDatasetBinding b) => new(b.ConsumerOwner, b.TenantId, Guid.Empty, b.GenerationId, ProjectionExecutionKind.DerivedExportReconciliation, b.OperationId, b.ClaimNumber, true);
var purchasingReader = new PurchasingCommonActualProjectionReader(purchaseStore, new Stub(ReadScope(purchasingBinding)));
var manufacturingReader = new ManufacturingCommonActualProjectionReader(manufacturingStore, new Stub(ReadScope(manufacturingBinding)));
purchaseStore.AllCompanies = manufacturingStore.AllCompanies = true;
bounds.Observe = true;
Check(await purchasingReader.ReadAsync(purchasingBinding) == expectedPurchasing, "Actual pure Purchasing handlers match independent publisher facts");
Check(await manufacturingReader.ReadAsync(manufacturingBinding) == expectedManufacturing, "Actual pure Manufacturing handlers match independent publisher facts");
Check(bounds.Reads >= 6, "Own actual keyset reads exceed100 and every SQL page bounded");
bounds.Observe = false;
Check(db.Set<ManufacturingScopeReference>().Count(r => r.Id == site) == 2, "Same manufacturing source ID valid across two companies");
Check(db.Set<PurchasingCatalogReference>().Count(r => r.Kind == "Currency") == 1 && db.Set<ManufacturingCurrencyReference>().Count() == 1, "Tenant global currency not duplicated per company");
var pUom = db.Set<PurchasingCatalogReference>().Single(r => r.Id == uoms[0].Id);
var mUom = db.Set<ManufacturingUomReference>().Single(r => r.Id == uoms[0].Id);
Check(pUom.Code == "U-DELTA" && mUom.Code == "U-DELTA" && pUom.Version == 5 && mUom.DecimalPlaces == 5, "Higher delta and sealed equal-derived reconcile, lower delta cannot replace");
var mCurrency = db.Set<ManufacturingCurrencyReference>().Single();
Check(mCurrency.Code == "USD-D" && mCurrency.IsDeleted && mCurrency.Symbol == "US$", "Independent evidence includes canonical derived currency tombstone/economics");
var supplier = new SupplySupplier { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Code = "MASTER", Name = "Business", Version = 19 };
var rate = new ManufacturingCostRate { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Version = 23 };
db.AddRange(supplier, rate);
// Wrong tenant and old epoch rows must never be copied into expected evidence or affect actual target evidence.
db.Add(new PurchasingCatalogReference { Id = uoms[0].Id, TenantId = tenant, GenerationId = ProjectionGenerations.Legacy, Kind = "Uom", Code = "OLD-BAD", Version = 999, ModifiedAt = time });
db.Add(new ManufacturingUomReference { Id = uoms[0].Id, TenantId = Guid.NewGuid(), GenerationId = generation, Code = "FOREIGN", Version = 999, ModifiedAt = time });
await db.SaveChangesAsync();
Check(await purchasingReader.ReadAsync(purchasingBinding) == expectedPurchasing && await manufacturingReader.ReadAsync(manufacturingBinding) == expectedManufacturing, "Legacy readiness corruption/foreign tenant cannot contaminate target evidence");
async Task Corrupt(Action mutate, Action restore, IOwnerActualProjectionReader reader, ProjectionDatasetBinding binding, CanonicalProjectionEvidence expected, IOwnerExpectedProjectionBuilder builder, ProjectionFactDataset dataset, string name)
{
    mutate(); await db.SaveChangesAsync();
    Check(await reader.ReadAsync(binding) != expected, name + " detected by own actual canonical reader");
    Check(await builder.BuildAsync(dataset) == expected, name + " cannot alter independent expected digest");
    restore(); await db.SaveChangesAsync();
    Check(await reader.ReadAsync(binding) == expected, name + " restoration matches facts");
}
var pCode = pUom.Code; await Corrupt(() => pUom.Code = "CORRUPT", () => pUom.Code = pCode, purchasingReader, purchasingBinding, expectedPurchasing, purchasingExpected, purchasingDataset, "Purchasing semantic Code");
await Corrupt(() => pUom.Version = 999, () => pUom.Version = 5, purchasingReader, purchasingBinding, expectedPurchasing, purchasingExpected, purchasingDataset, "Purchasing version999");
await Corrupt(() => pUom.IsDeleted = false, () => pUom.IsDeleted = true, purchasingReader, purchasingBinding, expectedPurchasing, purchasingExpected, purchasingDataset, "Purchasing tombstone");
var pTimestamp = pUom.ModifiedAt; await Corrupt(() => pUom.ModifiedAt = time.AddYears(1), () => pUom.ModifiedAt = pTimestamp, purchasingReader, purchasingBinding, expectedPurchasing, purchasingExpected, purchasingDataset, "Purchasing source audit");
var mCode = mUom.Code; await Corrupt(() => mUom.Code = "CORRUPT", () => mUom.Code = mCode, manufacturingReader, manufacturingBinding, expectedManufacturing, manufacturingExpected, manufacturingDataset, "Manufacturing semantic Code");
await Corrupt(() => mUom.Version = 999, () => mUom.Version = 5, manufacturingReader, manufacturingBinding, expectedManufacturing, manufacturingExpected, manufacturingDataset, "Manufacturing version999");
await Corrupt(() => mUom.IsDeleted = false, () => mUom.IsDeleted = true, manufacturingReader, manufacturingBinding, expectedManufacturing, manufacturingExpected, manufacturingDataset, "Manufacturing tombstone");
await Corrupt(() => mUom.DecimalPlaces = 0, () => mUom.DecimalPlaces = 5, manufacturingReader, manufacturingBinding, expectedManufacturing, manufacturingExpected, manufacturingDataset, "Manufacturing decimal facet");
var symbol = mCurrency.Symbol; await Corrupt(() => mCurrency.Symbol = "BAD", () => mCurrency.Symbol = symbol, manufacturingReader, manufacturingBinding, expectedManufacturing, manufacturingExpected, manufacturingDataset, "Manufacturing currency symbol facet");
foreach (var (reader, binding, expected, row) in new (IOwnerActualProjectionReader, ProjectionDatasetBinding, CanonicalProjectionEvidence, ProjectionEntity)[] { (purchasingReader, purchasingBinding, expectedPurchasing, pUom), (manufacturingReader, manufacturingBinding, expectedManufacturing, mUom) })
{
    db.Remove(row); await db.SaveChangesAsync(); Check(await reader.ReadAsync(binding) != expected, "Missing row detected"); db.Add(row); await db.SaveChangesAsync();
    var extra = row is PurchasingCatalogReference ? (ProjectionEntity)new PurchasingCatalogReference { Kind = "Uom", Code = "EXTRA" } : new ManufacturingUomReference { Code = "EXTRA" };
    extra.Id = Guid.NewGuid(); extra.TenantId = tenant; extra.GenerationId = generation; extra.ModifiedAt = time;
    db.Add(extra); await db.SaveChangesAsync(); Check(await reader.ReadAsync(binding) != expected, "Extra row detected"); db.Remove(extra); await db.SaveChangesAsync();
    Check(await reader.ReadAsync(binding) == expected, "Row-set restoration");
}
var pObserved = pUom.ObservedAt; pUom.ObservedAt = time.AddYears(5); pUom.CreatedBy = Guid.NewGuid(); pUom.CreatedAt = time.AddYears(5);
await db.SaveChangesAsync(); Check(await purchasingReader.ReadAsync(purchasingBinding) == expectedPurchasing, "Local observation/creation/actor excluded from semantic evidence");
Check(supplier.Version == 19 && rate.Version == 23 && purchaseStore.Publishes + manufacturingStore.Publishes == 0, "Evidence never mutates business keys/history/outbox");
foreach (var binding in new[] { purchasingBinding, manufacturingBinding })
{
    var good = ReadScope(binding);
    IOwnerActualProjectionReader Reader(ProjectionExecutionScope? scope) => binding.ConsumerOwner == "Purchasing.Common" ? new PurchasingCommonActualProjectionReader(purchaseStore, new Stub(scope)) : new ManufacturingCommonActualProjectionReader(manufacturingStore, new Stub(scope));
    ProjectionExecutionScope?[] wrong = [null, good with { Kind = ProjectionExecutionKind.CurrentEvent }, good with { Kind = ProjectionExecutionKind.StandbyReplay }, good with { AllCompanies = false }, good with { CompanyId = company }, good with { Owner = "Other" }, good with { TenantId = Guid.NewGuid() }, good with { GenerationId = Guid.NewGuid() }, good with { OperationId = Guid.NewGuid() }, good with { ClaimNumber = 4 }];
    foreach (var scope in wrong) await Reject(() => Reader(scope).ReadAsync(binding), "Reader accepted invalid readonly binding");
}
var queryCount = purchaseStore.Queries + manufacturingStore.Queries;
await purchasingExpected.BuildAsync(purchasingDataset); await manufacturingExpected.BuildAsync(manufacturingDataset);
Check(purchaseStore.Queries + manufacturingStore.Queries == queryCount, "Expected builders never read any stored projection/business row");
foreach (var (builder, dataset) in new (IOwnerExpectedProjectionBuilder, ProjectionFactDataset)[] { (purchasingExpected, purchasingDataset), (manufacturingExpected, manufacturingDataset) })
{
    await Reject(() => builder.BuildAsync(dataset with { Sources = dataset.Sources.Select(x => x with { SourceAlias = x.SourceAlias + "BAD" }).ToArray() }), "Wrong source aliases accepted");
    await Reject(() => builder.BuildAsync(dataset with { Binding = dataset.Binding with { ConsumerOwner = "Other" } }), "Wrong consumer accepted");
    using var canceled = new CancellationTokenSource(); canceled.Cancel();
    try { await builder.BuildAsync(dataset, canceled.Token); throw new Exception("Expected cancellation ignored"); } catch (OperationCanceledException) { checks++; }
    try { await (builder.Owner == "Purchasing.Common" ? purchasingReader : (IOwnerActualProjectionReader)manufacturingReader).ReadAsync(dataset.Binding, canceled.Token); throw new Exception("Actual cancellation ignored"); } catch (OperationCanceledException) { checks++; }
}
async Task BadFacts(Func<Facts, Facts> mutate, string label)
{
    var bad = mutate(facts.Copy());
    await Reject(() => new PurchasingCommonExpectedProjectionBuilder(bad).BuildAsync(purchasingDataset), "Purchasing " + label);
    await Reject(() => new ManufacturingCommonExpectedProjectionBuilder(bad).BuildAsync(manufacturingDataset), "Manufacturing " + label);
}
await BadFacts(f => { f.Entries[0] = f.Entries[0] with { Digest = new string('0', 64) }; return f; }, "payload mismatch");
await BadFacts(f => { f.Entries[0] = f.Entries[0] with { SealId = Guid.Empty }; return f; }, "unsealed authoritative fact");
await BadFacts(f => { f.Entries[0] = f.Entries[0] with { Alias = "Wrong" }; return f; }, "wrong alias");
await BadFacts(f => { f.Add(deltaUom with { EventId = Guid.NewGuid(), Name = "Conflict" }, "Uom", 1004, ProjectionFactOrigin.PostFreezeDelta); return f; }, "same-version unsealed conflict");
await BadFacts(f => { f.Add(deltaUom with { EventId = Guid.NewGuid(), Version = 6 }, "Uom", 1006, ProjectionFactOrigin.PostFreezeDelta); return f; }, "delta beyond binding head");
await BadFacts(f => { f.Add(uoms[0] with { EventId = Guid.NewGuid(), Version = 6 }, "Uom", 104, ProjectionFactOrigin.AuthoritativeFrozen); return f; }, "phase regression");
var collision = facts.Copy(); collision.Add(uoms[0] with { EventId = Guid.NewGuid(), Id = currency.Id, Version = 9 }, "Uom", 1004, ProjectionFactOrigin.PostFreezeDelta);
await Reject(() => new PurchasingCommonExpectedProjectionBuilder(collision).BuildAsync(purchasingDataset), "Cross-facet shared table key collision accepted");
var services = new ServiceCollection().AddPurchasingCommonSetup().AddManufacturingCommonSetup();
Check(services.Count(s => s.ServiceType == typeof(IOwnerExpectedProjectionBuilder)) == 2 && services.Count(s => s.ServiceType == typeof(IOwnerActualProjectionReader)) == 2 && !services.Any(s => s.ServiceType == typeof(IProjectionGenerationVerifier)), "Only genuine expected/actual SPI roles registered; no invented progress/verifier");
Console.WriteLine($"PASS: {checks} two-owner independent canonical SQLite assertions; no root seal/progress/provider-matrix certification.");

sealed class OwnDb(DbContextOptions<OwnDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder m) => m.AddPurchasingCommonSetupEntities().AddManufacturingCommonSetupEntities();
}
sealed record Stub(ProjectionExecutionScope? Current) : IProjectionExecutionContext;
sealed class Store<TModule>(OwnDb db, Guid tenant, Guid generation) : IModuleStore<TModule> where TModule : class
{
    public Guid Company; public bool AllCompanies; public int Publishes, Queries;
    public IQueryable<T> Query<T>() where T : class
    {
        Queries++;
        if (!typeof(ProjectionEntity).IsAssignableFrom(typeof(T)) || typeof(T).Assembly != typeof(TModule).Assembly) throw new Exception("Non-own projection read");
        return db.Set<T>().Where(x => EF.Property<Guid>(x, "TenantId") == tenant && EF.Property<Guid>(x, "GenerationId") == generation && (AllCompanies || EF.Property<Guid>(x, "CompanyId") == Company));
    }
    public void Add<T>(T row) where T : class { if (row is not ProjectionEntity p) throw new Exception("Business write"); p.GenerationId = generation; db.Add(row); }
    public void Remove<T>(T row) where T : class => throw new Exception("Destructive owner write");
    public Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default) => action(ct);
    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default) { Publishes++; throw new Exception("Outbox side effect"); }
    public async Task SaveChangesAsync(CancellationToken ct = default) => await db.SaveChangesAsync(ct);
}
sealed record Entry(IIntegrationEvent Message, string Alias, ProjectionFactOrigin Origin, long Position, Guid SealId, string Digest);
sealed class Facts : IFrozenProjectionFactReader
{
    public List<Entry> Entries = [];
    public void Add<T>(T fact, string alias, long position, ProjectionFactOrigin origin = ProjectionFactOrigin.AuthoritativeFrozen) where T : IIntegrationEvent => Entries.Add(new(fact, alias, origin, position, origin == ProjectionFactOrigin.PostFreezeDelta ? Guid.Empty : Guid.NewGuid(), Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact)))));
    public Facts Copy() => new() { Entries = [.. Entries] };
    public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset, [EnumeratorCancellation] CancellationToken ct = default) where T : class
    {
        foreach (var entry in Entries.Where(e => e.Message is T)) { ct.ThrowIfCancellationRequested(); yield return new((T)(object)entry.Message, entry.Origin, entry.Position, entry.Alias, entry.SealId, entry.Digest); await Task.CompletedTask; }
    }
}
sealed class Bounds : DbCommandInterceptor
{
    public bool Observe; public int Reads;
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    {
        if (Observe) { Reads++; if (!command.CommandText.Contains("LIMIT") || command.Parameters.Cast<DbParameter>().Any(x => x.Value is int n && n > 100)) throw new Exception("Unbounded own actual SQL read"); }
        return ValueTask.FromResult(result);
    }
}
