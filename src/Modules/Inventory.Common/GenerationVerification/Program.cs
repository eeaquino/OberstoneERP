using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Purchasing.Common;
using OberstoneERP.Modules.Purchasing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

var checks = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception(label); checks++; }
await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
await using var db = new OwnersDb(new DbContextOptionsBuilder<OwnersDb>().UseSqlite(connection).Options);
await db.Database.EnsureCreatedAsync(); // Disposable SQLite only; no application DB/backfill.
var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var company2 = Guid.NewGuid(); var standby = Guid.NewGuid();
Type[] projections = [typeof(InventoryScopeReference), typeof(InventoryPartReference), typeof(PurchasingCatalogReference), typeof(ManufacturingScopeReference), typeof(ManufacturingUomReference), typeof(ManufacturingCurrencyReference)];
foreach (var type in projections)
{
    var model = db.Model.FindEntityType(type)!;
    Check(model.FindPrimaryKey()!.Properties.Select(p => p.Name).SequenceEqual(new[] { "TenantId", "CompanyId", "GenerationId", "Id" }), type.Name + " epoch primary key");
    Check((Guid)model.FindProperty("GenerationId")!.GetDefaultValue()! == ProjectionGenerations.Legacy && ProjectionGenerations.Legacy != Guid.Empty, type.Name + " fixed legacy SQL default");
    Check(model.FindProperty("Version")!.IsConcurrencyToken, type.Name + " version concurrency unchanged");
    Check(model.GetIndexes().Where(i => i.IsUnique).All(i => new[] { "TenantId", "CompanyId", "GenerationId" }.All(n => i.Properties.Any(p => p.Name == n))), type.Name + " no naked unique index");
    var id = Guid.NewGuid();
    foreach (var epoch in new[] { ProjectionGenerations.Legacy, standby })
    foreach (var co in new[] { company, company2 })
    {
        var row = (ProjectionEntity)Activator.CreateInstance(type)!;
        Check(row.GenerationId == ProjectionGenerations.Legacy, type.Name + " initial legacy CLR default");
        row.Id = id; row.TenantId = tenant; row.CompanyId = co; row.GenerationId = epoch; row.Version = 7;
        db.Add(row);
    }
    await db.SaveChangesAsync();
}
Check(db.ChangeTracker.Entries<ProjectionEntity>().Count() == 24, "Same source ID persists across both epochs and companies for all six classes");
foreach (var type in new[] { typeof(SupplySupplier), typeof(SupplierService), typeof(ManufacturingCostRate), typeof(ManufacturingCostRateGuard), typeof(PurchasingBootstrapReceipt), typeof(InventoryReferenceBootstrapReceipt) })
{
    var model = db.Model.FindEntityType(type)!;
    Check(model.FindPrimaryKey()!.Properties.Select(p => p.Name).SequenceEqual(new[] { "Id" }) && model.FindProperty("GenerationId") == null, type.Name + " business/command key unchanged");
    Check(model.FindProperty("Version")!.IsConcurrencyToken, type.Name + " concurrency unchanged");
}
Check(db.Model.FindEntityType(typeof(UnitOfMeasure))!.FindProperty("GenerationId") == null, "Inventory business master unchanged");
var supplier = new SupplySupplier { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Code = "BUS", Name = "Business", Version = 19 };
var rate = new ManufacturingCostRate { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Version = 23 };
db.AddRange(supplier, rate); await db.SaveChangesAsync();
var services = new ServiceCollection().AddInventoryCommonSetup().AddPurchasingCommonSetup().AddManufacturingCommonSetup();
using var provider = services.BuildServiceProvider();
var registrations = provider.GetServices<ProjectionHandlerRegistration>().ToArray();
Check(registrations.Length == 8 && registrations.All(r => r.Role == RebuildHandlerRole.Projection), "Exactly eight concrete projection role entries");
Check(registrations.GroupBy(r => r.Owner).Select(g => (g.Key, g.Count())).ToHashSet().SetEquals(new[] { ("Inventory.Common", 2), ("Purchasing.Common", 3), ("Manufacturing.Common", 3) }), "Owner role counts");
foreach (var registration in registrations)
    Check(registration.HandlerType.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>) && i.GenericTypeArguments[0] == registration.EventType), "Actual publisher contract: " + registration.HandlerType.Name);
var inv = new TestStore<InventoryCommonModule>(db, tenant, company, standby);
var pur = new TestStore<PurchasingCommonModule>(db, tenant, company, standby);
var man = new TestStore<ManufacturingCommonModule>(db, tenant, company, standby);
var site = new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Id = Guid.NewGuid(), Kind = "Site", Code = "SITE", Name = "Site", Version = 4, IsActive = false, IsDeleted = true };
var coFact = site with { Id = company, Kind = "Company" };
var uom = new InventoryReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Uom", Code = "U", Name = "Uom", Version = 4, IsActive = false, IsDeleted = true, DecimalPlaces = 3, UomClass = 1 };
var currency = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Currency", Code = "USD", Name = "Dollar", Version = 4, IsActive = false, IsDeleted = true, DecimalPlaces = 2 };
var part = new PartChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Id = Guid.NewGuid(), BaseUomId = uom.Id, PartNumber = "PART", Name = "Part", ItemType = "Stock", ProductType = "Manufactured", SetupStatus = "Ready", LifecycleStatus = "Active", RevisionControl = "None", SerialTracking = "None", LotTracking = "None", Version = 4, IsActive = false };
async Task ApplyAll()
{
    await new InventoryScopeReferenceHandler(inv).HandleAsync(site);
    await new InventoryPartReferenceHandler(inv).HandleAsync(part);
    await new PurchasingScopeReferenceHandler(pur).HandleAsync(coFact);
    await new PurchasingCurrencyReferenceHandler(pur).HandleAsync(currency);
    await new PurchasingUomReferenceHandler(pur).HandleAsync(uom);
    await new ManufacturingScopeReferenceHandler(man).HandleAsync(site);
    await new ManufacturingUomReferenceHandler(man).HandleAsync(uom);
    await new ManufacturingCurrencyReferenceHandler(man).HandleAsync(currency);
}
await ApplyAll();
Check(inv.Adds + pur.Adds + man.Adds == 8, "All real handlers insert only standby references");
Check(db.ChangeTracker.Entries<ProjectionEntity>().Count(e => e.Entity.GenerationId == standby && e.Entity.Version == 4) == 8, "All handler writes stamped by test store scope, not owner force flags");
var saves = inv.Saves + pur.Saves + man.Saves;
await ApplyAll();
Check(inv.Saves + pur.Saves + man.Saves == saves, "Same-version live guard retained for all handlers");
site = site with { Version = 3, IsActive = true, IsDeleted = false }; coFact = coFact with { Version = 3, IsActive = true, IsDeleted = false }; uom = uom with { Version = 3, IsActive = true, IsDeleted = false }; currency = currency with { Version = 3, IsActive = true, IsDeleted = false }; part = part with { Version = 3, IsActive = true };
await ApplyAll();
Check(inv.Saves + pur.Saves + man.Saves == saves, "Stale events cannot resurrect reference tombstones");
Check(supplier.Version == 19 && rate.Version == 23 && db.ChangeTracker.Entries<ProjectionEntity>().Count(e => e.Entity.GenerationId == ProjectionGenerations.Legacy) == 12, "Standby leaves business versions/history and legacy rows untouched");
Check(inv.Publishes + pur.Publishes + man.Publishes == 0, "No own outbox/business side effects");
inv.Generation = pur.Generation = man.Generation = ProjectionGenerations.Legacy;
await ApplyAll();
Check(db.ChangeTracker.Entries<ProjectionEntity>().Count(e => e.Entity.GenerationId == ProjectionGenerations.Legacy && e.Entity.Version == 3) == 8, "All eight handlers also support initial legacy fake-store baseline");
Check(inv.Publishes + pur.Publishes + man.Publishes == 0 && supplier.Version == 19 && rate.Version == 23, "Legacy references likewise cause no business/outbox mutations");
checks += await SourceGuardChecks.Run(db, tenant, Guid.NewGuid(), standby);
Check(supplier.Version == 19 && rate.Version == 23, "Canonical standby corrections preserve business versions/history");
// Unit stub metadata binding is not a persisted root seal/claim proof; real coordinator imports remain the parent integration gate.
Console.WriteLine($"PASS: {checks} finite owner-generation SQLite checks; test store is NOT root runtime/certification or authoritative fact-import proof.");

sealed class OwnersDb(DbContextOptions<OwnersDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<UnitOfMeasure>().Ignore(x => x.BaseConversions).Ignore(x => x.TargetConversions);
        m.Entity<UnitOfMeasureConversion>().Ignore(x => x.BaseUom).Ignore(x => x.TargetUom);
        m.Entity<Warehouse>().Ignore(x => x.Company).Ignore(x => x.Site).Ignore(x => x.StorageLocations);
        m.Entity<StorageLocation>().Ignore(x => x.Company).Ignore(x => x.Warehouse).Ignore(x => x.StorageZone).Ignore(x => x.StorageBins);
        m.Entity<StorageBin>().Ignore(x => x.Company).Ignore(x => x.Warehouse).Ignore(x => x.StorageLocation);
        m.Entity<StorageZone>().Ignore(x => x.Company).Ignore(x => x.Warehouse).Ignore(x => x.StorageLocations);
        m.AddInventoryCommonSetupEntities().AddPurchasingCommonSetupEntities().AddManufacturingCommonSetupEntities();
    }
}
// Explicit scoped SQLite test double only. Production generation routing belongs to RootModuleStore.
sealed class TestStore<TModule>(OwnersDb db, Guid tenant, Guid company, Guid generation) : IModuleStore<TModule> where TModule : class
{
    public int Adds, Saves, Publishes;
    public Guid Generation { get; set; } = generation;
    public IQueryable<T> Query<T>() where T : class => db.Set<T>().Where(x => EF.Property<Guid>(x, "TenantId") == tenant && (EF.Property<Guid>(x, "CompanyId") == company || EF.Property<Guid>(x, "CompanyId") == Guid.Empty) && EF.Property<Guid>(x, "GenerationId") == Generation);
    public void Add<T>(T entity) where T : class { if (entity is not ProjectionEntity row) throw new Exception("Business mutation"); row.GenerationId = Generation; Adds++; db.Add(entity); }
    public void Remove<T>(T entity) where T : class => throw new Exception("Destructive mutation");
    public Task<TResult> WriteAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default) => action(ct);
    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default) { Publishes++; throw new Exception("Unexpected outbox side effect"); }
    public async Task SaveChangesAsync(CancellationToken ct = default) { Saves++; if (db.ChangeTracker.Entries().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && e.Entity is not ProjectionEntity)) throw new Exception("Non-projection write"); await db.SaveChangesAsync(ct); }
}
