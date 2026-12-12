using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;

internal static class BomCanonicalVerification
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = new BomCanonicalDb(new DbContextOptionsBuilder<BomCanonicalDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var company2 = Guid.NewGuid(); var generation = Guid.NewGuid(); var oldGeneration = Guid.NewGuid();
        var partId = Guid.NewGuid(); var revisionId = Guid.NewGuid(); var uom = Guid.NewGuid(); var targetUom = Guid.NewGuid(); var conversionId = Guid.NewGuid();
        var itemConversionId = Guid.NewGuid(); var siteId = Guid.NewGuid();
        var audit = new DateTimeOffset(2021, 4, 5, 6, 7, 8, TimeSpan.FromHours(2));
        var binding = new ProjectionDatasetBinding(Guid.NewGuid(), Guid.NewGuid(), tenant, generation, new string('A', 64), 500,
            "Manufacturing.BillOfMaterials", new string('B', 64), 4);
        var sources = BomExpectedProjectionBuilder.Sources.Concat(Enumerable.Range(0, 8).Select(i => new ProjectionSourceContract("Other" + i, "Closed" + i, "Alias" + i))).ToArray();
        var dataset = new ProjectionFactDataset(binding, sources, 400, 100); var feed = new BomCanonicalFacts(); var seal = Guid.NewGuid();
        void Add<T>(T fact, ProjectionFactOrigin origin, long position, string alias) where T : class => feed.Entries.Add(new FrozenProjectionFact<T>(fact, origin, position,
            alias, origin == ProjectionFactOrigin.PostFreezeDelta ? Guid.Empty : seal, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact)))));
        var part = new PartChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit, TenantId = tenant, CompanyId = company, Id = partId, Version = 5,
            PartNumber = "PART", Name = "Part", BaseUomId = uom, ItemType = "Manufactured", ProductType = "Material", SetupStatus = "Ready", LifecycleStatus = "Active",
            RevisionControl = "Required", SerialTracking = "Individual", LotTracking = "None", IsActive = true };
        Add(part, ProjectionFactOrigin.AuthoritativeFrozen, 1, "Part");
        Add(part with { EventId = Guid.NewGuid(), CompanyId = company2, LifecycleStatus = "Discontinued" }, ProjectionFactOrigin.AuthoritativeFrozen, 2, "Part");
        Add(part with { EventId = Guid.NewGuid(), PartNumber = "RECONCILED", LifecycleStatus = "OnHold" }, ProjectionFactOrigin.DerivedFrozen, 0, "Part");
        var revision = new RevisionReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit, TenantId = tenant, CompanyId = company, Id = revisionId, Version = 7,
            PartId = partId, PartVersion = 5, RevisionCode = "A", Status = "Approved", IsActive = true, IsDefault = true, EffectiveFrom = new(2020, 1, 1), EffectiveTo = new(2025, 1, 1) };
        Add(revision, ProjectionFactOrigin.AuthoritativeFrozen, 1, "Revision");
        Add(revision with { EventId = Guid.NewGuid(), Status = "Retired", IsActive = false, IsDefault = false }, ProjectionFactOrigin.DerivedFrozen, 0, "Revision");
        var inventory = new InventoryReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit, TenantId = tenant, CompanyId = Guid.Empty, Id = uom, Version = 3,
            Kind = "Uom", Code = "EA", Name = "Each", IsActive = true, UomClass = 1, DecimalPlaces = 0 };
        var conversion = inventory with { EventId = Guid.NewGuid(), Id = conversionId, Kind = "Conversion", Code = "EA-BOX", Name = "Box", BaseUomId = uom,
            TargetUomId = targetUom, ConversionFactor = 12m, DecimalPlaces = 3 };
        Add(inventory, ProjectionFactOrigin.AuthoritativeFrozen, 1, "Inventory");
        Add(conversion, ProjectionFactOrigin.AuthoritativeFrozen, 2, "Inventory");
        Add(conversion with { EventId = Guid.NewGuid(), Id = itemConversionId, CompanyId = company, ItemId = partId }, ProjectionFactOrigin.AuthoritativeFrozen, 3, "Inventory");
        Add(inventory with { EventId = Guid.NewGuid(), Id = Guid.NewGuid(), Kind = "Warehouse", CompanyId = company }, ProjectionFactOrigin.AuthoritativeFrozen, 4, "Inventory");
        Add(conversion with { EventId = Guid.NewGuid(), ConversionFactor = 24m, IsDeleted = true }, ProjectionFactOrigin.DerivedFrozen, 0, "Inventory");
        long ordinal = 0;
        foreach (var c in new[] { company, company2 })
            Add(new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit, TenantId = tenant, CompanyId = c, Id = c, Version = 10,
                Kind = "Company", Code = "CO", Name = "Company", IsActive = true }, ProjectionFactOrigin.AuthoritativeFrozen, ++ordinal, "Scope");
        ScopeReferenceChangedV1? site = null;
        for (var i = 0; i < 105; i++)
        {
            var id = i == 0 ? siteId : Guid.NewGuid();
            foreach (var c in new[] { company, company2 })
            {
                var m = new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit, TenantId = tenant, CompanyId = c, Id = id, Version = 10,
                    Kind = "Site", Code = "S" + i, Name = "Site " + i, IsActive = true };
                if (i == 0 && c == company) site = m;
                Add(m, ProjectionFactOrigin.AuthoritativeFrozen, ++ordinal, "Scope");
            }
        }
        Add(site! with { EventId = Guid.NewGuid(), IsDeleted = true }, ProjectionFactOrigin.DerivedFrozen, 0, "Scope");
        Add(site! with { EventId = Guid.NewGuid(), Version = 11, Code = "DELTA", IsDeleted = true, Timestamp = audit.AddDays(1) }, ProjectionFactOrigin.PostFreezeDelta, 401, "Scope");
        Add(site! with { EventId = Guid.NewGuid(), Version = 2, Code = "STALE" }, ProjectionFactOrigin.PostFreezeDelta, 402, "Scope");
        var store = new BomCanonicalStore(db); var context = new BomCanonicalContext();
        var parts = new BomPartReferenceHandler(store, context); var revisions = new BomRevisionReferenceHandler(store, context);
        var inventories = new BomInventoryReferenceHandler(store, context); var scopes = new BomScopeReferenceHandler(store, context);
        foreach (var entry in feed.Entries)
        {
            var (message, origin, position) = Unwrap(entry);
            var messageCompany = message switch { PartChangedV1 p => p.CompanyId, RevisionReferenceChangedV1 r => r.CompanyId,
                InventoryReferenceChangedV1 i => i.CompanyId, ScopeReferenceChangedV1 s => s.CompanyId, _ => throw new Exception() };
            var publisher = message is ScopeReferenceChangedV1 ? "Finance.Common" : message is InventoryReferenceChangedV1 ? "Inventory.Common" : "Inventory.Items";
            context.Current = new(binding.ConsumerOwner, tenant, messageCompany, generation, ProjectionExecutionKind.StandbyReplay, binding.OperationId, binding.ClaimNumber,
                Import: origin == ProjectionFactOrigin.PostFreezeDelta ? null : new(Guid.NewGuid(), publisher, position, message.EventId, message.GetType().FullName!,
                    Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message, message.GetType()))),
                    origin == ProjectionFactOrigin.AuthoritativeFrozen ? ProjectionImportKind.AuthoritativeFrozen : ProjectionImportKind.DerivedReconciliation));
            switch (message) { case PartChangedV1 p: await parts.HandleAsync(p); break; case RevisionReferenceChangedV1 r: await revisions.HandleAsync(r); break;
                case InventoryReferenceChangedV1 i: await inventories.HandleAsync(i); break; case ScopeReferenceChangedV1 s: await scopes.HandleAsync(s); break; }
        }
        db.Add(new BomReference { Id = partId, TenantId = tenant, CompanyId = company, GenerationId = oldGeneration, Kind = "Part", Code = "POISON",
            SourceVersion = 999, Version = 999, ObservedAt = audit, IsActive = true });
        db.Add(new BomReference { Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = company, GenerationId = generation, Kind = "Part", SourceVersion = 77, ObservedAt = audit });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var expected = new BomExpectedProjectionBuilder(feed); var actual = new BomActualProjectionReader(store, context);
        var trusted = new ProjectionExecutionScope(binding.ConsumerOwner, tenant, Guid.Empty, generation, ProjectionExecutionKind.DerivedExportReconciliation,
            binding.OperationId, binding.ClaimNumber, AllCompanies: true); context.Current = trusted;
        int checks = 0;
        void Check(bool ok, string why) { if (!ok) throw new Exception(why); checks++; Console.WriteLine("PASS BOM canonical " + why); }
        var services = new ServiceCollection().AddBillOfMaterialsSetup();
        Check(services.Any(x => x.ServiceType == typeof(IOwnerExpectedProjectionBuilder) && x.ImplementationType == typeof(BomExpectedProjectionBuilder)) &&
            services.Any(x => x.ServiceType == typeof(IOwnerActualProjectionReader) && x.ImplementationType == typeof(BomActualProjectionReader)), "two canonical services only, no capability or progress claim");
        store.Queries.Clear(); var wanted = await expected.BuildAsync(dataset); var observed = await actual.ReadAsync(binding);
        Check(wanted == observed && wanted.RowCount == 218, "four actual handlers match independent typed recipe;12-source union filtered to218 rows");
        Check(store.Queries.Count == 3 && store.Queries.All(x => x == typeof(BomReference)), "actual own-only keyset100 three pages, no master/operation/receipt query");
        Check(feed.Types.Distinct().Count() == 4, "expected only four closed publisher streams, never stored projection input");
        var partRow = await db.Set<BomReference>().AsNoTracking().SingleAsync(x => x.GenerationId == generation && x.CompanyId == company && x.Id == partId);
        Check(partRow.SourceVersion == 5 && partRow.Version != partRow.SourceVersion && !partRow.IsActive && partRow.Code == "RECONCILED" && partRow.ObservedAt == audit,
            "Part lifecycle normalization and actual SourceVersion/sourceAudit independent from local Version clock");
        Check(await db.Set<BomReference>().CountAsync(x => x.GenerationId == generation && x.Id == partId) == 2 &&
            await db.Set<BomReference>().CountAsync(x => x.GenerationId == generation && x.CompanyId == Guid.Empty) == 2, "company scoped duplicate IDs and global Uom/Conversion only");
        Check(!await db.Set<BomReference>().AnyAsync(x => x.GenerationId == generation && x.Kind == "Warehouse"), "irrelevant inventory warehouse source filtered, source count not row count");
        Check((await db.Set<BomReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == company && x.Id == siteId)).SourceVersion == 11,
            "auth-derived-delta source order, equal sealed correction, lower source ignored");
        db.ChangeTracker.Clear();
        async Task Corrupt(Guid id, Guid c, Action<BomReference> change, string label)
        {
            var r = await db.Set<BomReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == c && x.Id == id);
            var saved = db.Entry(r).CurrentValues.Clone(); change(r); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            bool detected; try { detected = await actual.ReadAsync(binding) != wanted; } catch (InvalidOperationException) { detected = true; }
            Check(detected && await expected.BuildAsync(dataset) == wanted, label + "; expected unchanged");
            var restore = await db.Set<BomReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == c && x.Id == id);
            db.Entry(restore).CurrentValues.SetValues(saved); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        }
        await Corrupt(partId, company, x => x.SourceVersion = 999, "higher SourceVersion999 detected");
        await Corrupt(partId, company, x => x.Code = "BAD", "wrong Code detected");
        await Corrupt(partId, company, x => x.Status = "Inactive", "status corruption detected");
        await Corrupt(partId, company, x => x.BaseUomId = Guid.NewGuid(), "BaseUom corruption detected");
        await Corrupt(partId, company, x => x.SerialTracking = "None", "SerialTracking corruption detected");
        await Corrupt(partId, company, x => x.RevisionControl = "None", "RevisionControl corruption detected");
        await Corrupt(partId, company, x => x.ItemType = "Purchased", "ItemType corruption detected");
        await Corrupt(revisionId, company, x => x.PartVersion = 999, "PartVersion pin corruption detected");
        await Corrupt(revisionId, company, x => x.EffectiveFrom = new DateOnly(2029, 1, 1), "historical effectivity corruption detected");
        await Corrupt(revisionId, company, x => x.IsDefault = true, "revision default corruption detected");
        await Corrupt(conversionId, Guid.Empty, x => x.Factor = 999, "conversion Factor corruption detected");
        await Corrupt(conversionId, Guid.Empty, x => x.TargetUomId = Guid.NewGuid(), "TargetUom corruption detected");
        await Corrupt(uom, Guid.Empty, x => x.DecimalPlaces = 9, "Decimals corruption detected");
        await Corrupt(uom, Guid.Empty, x => x.UomClass = 999, "UomClass corruption detected");
        await Corrupt(siteId, company, x => x.IsActive = true, "normalized tombstone/eligibility corruption detected");
        await Corrupt(siteId, company, x => x.ObservedAt = audit.AddDays(20), "original source audit corruption detected");
        await Corrupt(partId, company, x => x.Kind = "Currency", "unsupported kind corruption detected");
        var missing = await db.Set<BomReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == company && x.Id == partId);
        db.Remove(missing); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) != wanted && await expected.BuildAsync(dataset) == wanted, "dropped physical row detected without expected self-count");
        db.Add(missing); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var extra = new BomReference { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, GenerationId = generation, Kind = "Part", Code = "EXTRA", SourceVersion = 1, ObservedAt = audit };
        db.Add(extra); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) != wanted && await expected.BuildAsync(dataset) == wanted, "extra physical row detected independently");
        db.Remove(extra); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var local = await db.Set<BomReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == company && x.Id == partId);
        local.Version = 1001; local.ModifiedAt = local.CreatedAt = DateTimeOffset.UtcNow; local.ModifiedBy = local.CreatedBy = Guid.NewGuid();
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) == wanted, "local Version/ModifiedAt/actors excluded; SourceVersion/ObservedAt authoritative");
        foreach (var invalid in new ProjectionExecutionScope?[] { null, trusted with { Kind = ProjectionExecutionKind.StandbyReplay }, trusted with { AllCompanies = false },
            trusted with { Owner = "Other" }, trusted with { TenantId = Guid.NewGuid() }, trusted with { GenerationId = oldGeneration },
            trusted with { OperationId = Guid.NewGuid() }, trusted with { ClaimNumber = 5 } })
        {
            context.Current = invalid; store.Queries.Clear();
            try { await actual.ReadAsync(binding); throw new Exception("Missing scope rejection"); }
            catch (InvalidOperationException) { Check(store.Queries.Count == 0, "invalid actual scope rejected before ANY query"); }
        }
        context.Current = trusted;
        var first = (FrozenProjectionFact<PartChangedV1>)feed.Entries[0];
        foreach (var bad in new[] { first with { SealId = Guid.Empty }, first with { PayloadDigest = new string('0', 64) }, first with { SourceAlias = "Wrong" }, first with { Position = -1 } })
        {
            feed.Entries[0] = bad;
            try { await expected.BuildAsync(dataset); throw new Exception("Missing source evidence rejection"); }
            catch (InvalidOperationException) { Check(true, "bad seal/hash/alias/sourceposition rejected"); }
        }
        feed.Entries[0] = first;
        // Same physical company/id cannot move to Revision even though aliases/contracts differ.
        var collision = new FrozenProjectionFact<RevisionReferenceChangedV1>(revision with { Id = partId }, ProjectionFactOrigin.AuthoritativeFrozen, 1, "Revision", seal, "");
        collision = collision with { PayloadDigest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(collision.Fact))) };
        var revisionIndex = feed.Entries.FindIndex(x => x is FrozenProjectionFact<RevisionReferenceChangedV1>); var savedRevision = feed.Entries[revisionIndex];
        feed.Entries[revisionIndex] = collision;
        try { await expected.BuildAsync(dataset); throw new Exception("Missing cross-kind collision rejection"); }
        catch (InvalidOperationException) { Check(true, "cross-stream physical key Kind collision rejected, no Kind invented in PK"); }
        feed.Entries[revisionIndex] = savedRevision;
        using (var cancel = new CancellationTokenSource())
        {
            cancel.Cancel(); store.Queries.Clear();
            try { await actual.ReadAsync(binding, cancel.Token); throw new Exception("Missing actual cancellation"); }
            catch (OperationCanceledException) { Check(store.Queries.Count == 0, "actual precancellation before query"); }
        }
        using (var cancel = new CancellationTokenSource())
        {
            store.Queries.Clear(); store.OnQuery = () => { if (store.Queries.Count == 2) cancel.Cancel(); };
            try { await actual.ReadAsync(binding, cancel.Token); throw new Exception("Missing actual page cancellation"); }
            catch (OperationCanceledException) { Check(store.Queries.Count == 2, "actual cancellation between bounded100 company/id pages"); }
            store.OnQuery = null;
        }
        using (var cancel = new CancellationTokenSource())
        {
            feed.OnRead = () => cancel.Cancel();
            try { await expected.BuildAsync(dataset, cancel.Token); throw new Exception("Missing expected cancellation"); }
            catch (OperationCanceledException) { Check(true, "expected cancellation between publisher facts"); }
            feed.OnRead = null;
        }
        Check(store.Publishes == 0 && await db.Set<BomReleaseOperation>().CountAsync() == 0 && await db.Set<BomChangeExecutionReceipt>().CountAsync() == 0 &&
            await db.Set<BomReference>().CountAsync(x => x.GenerationId == oldGeneration && x.SourceVersion == 999) == 1, "old corrupt projections untouched, zero master/outbox/operation/receipt mutations");
        Console.WriteLine($"BOM canonical verification: {checks} assertions passed; disposable SQLite only.");
    }
    private static (IIntegrationEvent, ProjectionFactOrigin, long) Unwrap(object entry) => entry switch {
        FrozenProjectionFact<PartChangedV1> p => (p.Fact, p.Origin, p.Position), FrozenProjectionFact<RevisionReferenceChangedV1> r => (r.Fact, r.Origin, r.Position),
        FrozenProjectionFact<InventoryReferenceChangedV1> i => (i.Fact, i.Origin, i.Position), FrozenProjectionFact<ScopeReferenceChangedV1> s => (s.Fact, s.Origin, s.Position), _ => throw new Exception()
    };
}
internal sealed class BomCanonicalContext : IProjectionExecutionContext { public ProjectionExecutionScope? Current { get; set; } }
internal sealed class BomCanonicalDb(DbContextOptions<BomCanonicalDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model) => model.AddBillOfMaterialsSetupEntities();
}
internal sealed class BomCanonicalFacts : IFrozenProjectionFactReader
{
    public List<object> Entries { get; } = []; public List<Type> Types { get; } = []; public Action? OnRead { get; set; }
    public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset, [EnumeratorCancellation] CancellationToken ct = default) where T : class
    {
        Types.Add(typeof(T)); foreach (var entry in Entries.OfType<FrozenProjectionFact<T>>())
        { ct.ThrowIfCancellationRequested(); OnRead?.Invoke(); yield return entry; await Task.CompletedTask; }
    }
}
internal sealed class BomCanonicalStore(BomCanonicalDb db) : IModuleStore<BillOfMaterialsModule>
{
    public List<Type> Queries { get; } = []; public int Publishes { get; private set; } public Action? OnQuery { get; set; }
    public IQueryable<T> Query<T>() where T : class { Queries.Add(typeof(T)); OnQuery?.Invoke(); if (typeof(T) != typeof(BomReference)) throw new Exception("Canonical path queried master/operation/receipt"); return db.Set<T>(); }
    public void Add<T>(T entity) where T : class { if (typeof(T) != typeof(BomReference)) throw new Exception("Non-reference mutation"); db.Add(entity); }
    public void Remove<T>(T entity) where T : class => throw new Exception("Unexpected remove");
    public async Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try { var result = await action(ct); await tx.CommitAsync(ct); db.ChangeTracker.Clear(); return result; }
        catch { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); throw; }
    }
    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default) { Publishes++; throw new Exception("Canonical path published"); }
}
