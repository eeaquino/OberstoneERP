using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Setup;

internal static class CanonicalVerification
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        var commands = new ReadCommands();
        await using var db = new DerivedDb(new DbContextOptionsBuilder<DerivedDb>().UseSqlite(connection).AddInterceptors(commands).Options);
        await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid(); var companies = new[] { Guid.NewGuid(), Guid.NewGuid() }; var currency = Guid.NewGuid();
        var generation = Guid.NewGuid(); var oldGeneration = Guid.NewGuid(); var operation = Guid.NewGuid();
        var sourceAudit = new DateTimeOffset(2022, 3, 4, 5, 6, 7, TimeSpan.FromHours(5));
        var binding = new ProjectionDatasetBinding(Guid.NewGuid(), operation, tenant, generation, new string('A', 64), 500,
            "Finance.Controlling", new string('B', 64), 4);
        var sources = ControllingExpectedProjectionBuilder.Sources.Concat(Enumerable.Range(0, 10)
            .Select(i => new ProjectionSourceContract("Other" + i, "Closed.Contract" + i, "Alias" + i))).ToArray();
        var dataset = new ProjectionFactDataset(binding, sources, 400, 100);
        var feed = new CanonicalFacts(); var seal = Guid.NewGuid();
        void Add<T>(T message, ProjectionFactOrigin origin, long position, string alias) where T : class => feed.Entries.Add(
            new FrozenProjectionFact<T>(message, origin, position, alias, origin == ProjectionFactOrigin.PostFreezeDelta ? Guid.Empty : seal,
                Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message)))));
        long position = 0;
        foreach (var company in companies)
            Add(new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = sourceAudit, TenantId = tenant, CompanyId = company,
                Id = company, Version = 1, Kind = "Company", Code = "CO", Name = "Company", CurrencyId = currency, IsActive = true },
                ProjectionFactOrigin.AuthoritativeFrozen, ++position, "Scope");
        var siteIds = new List<Guid>();
        for (var i = 0; i < 105; i++)
        {
            var id = Guid.NewGuid(); siteIds.Add(id);
            foreach (var company in companies)
                Add(new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = sourceAudit, TenantId = tenant, CompanyId = company,
                    Id = id, Version = 7, Kind = "Site", Code = "S" + i, Name = "Site " + i, TimeZoneId = "UTC", IsActive = i % 3 != 0, IsDeleted = i % 11 == 0 },
                    ProjectionFactOrigin.AuthoritativeFrozen, ++position, "Scope");
        }
        var first = ((FrozenProjectionFact<ScopeReferenceChangedV1>)feed.Entries.First(x => x is FrozenProjectionFact<ScopeReferenceChangedV1> s && s.Fact.Id == siteIds[0])).Fact;
        Add(first with { EventId = Guid.NewGuid(), Code = "DERIVED", Name = "Reconciled", IsActive = false, IsDeleted = true, TimeZoneId = "Europe/Paris" },
            ProjectionFactOrigin.DerivedFrozen, 0, "Scope");
        var delta = first with { EventId = Guid.NewGuid(), Id = siteIds[1], Version = 8, Code = "DELTA", Timestamp = sourceAudit.AddDays(2), IsDeleted = true, IsActive = false };
        Add(delta, ProjectionFactOrigin.PostFreezeDelta, 401, "Scope");
        Add(delta with { EventId = Guid.NewGuid(), Version = 2, Code = "STALE" }, ProjectionFactOrigin.PostFreezeDelta, 402, "Scope");
        var currencyFact = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = sourceAudit, TenantId = tenant,
            Id = currency, Version = 19, Kind = "Currency", Code = "USD", Name = "Dollar", IsActive = true, Locale = "en-US", Symbol = "$", DecimalPlaces = 2 };
        Add(currencyFact, ProjectionFactOrigin.AuthoritativeFrozen, 1, "Bootstrap");
        Add(currencyFact with { EventId = Guid.NewGuid(), IsActive = false, IsDeleted = true, Symbol = "US$" }, ProjectionFactOrigin.DerivedFrozen, 0, "Bootstrap");
        var store = new CanonicalStore(db); var context = new DerivedContext();
        var scopeHandler = new ControllingScopeReferenceHandler(store, context); var currencyHandler = new ControllingCurrencyReferenceHandler(store, context);
        foreach (var entry in feed.Entries)
        {
            IIntegrationEvent message; ProjectionFactOrigin origin; long ordinal;
            if (entry is FrozenProjectionFact<ScopeReferenceChangedV1> s) { message = s.Fact; origin = s.Origin; ordinal = s.Position; }
            else { var b = (FrozenProjectionFact<BootstrapReferenceChangedV1>)entry; message = b.Fact; origin = b.Origin; ordinal = b.Position; }
            var company = message is ScopeReferenceChangedV1 scopeFact ? scopeFact.CompanyId : Guid.Empty;
            context.Current = new("Finance.Controlling", tenant, company, generation, ProjectionExecutionKind.StandbyReplay, operation, 4,
                Import: origin == ProjectionFactOrigin.PostFreezeDelta ? null : new(Guid.NewGuid(), "Finance.Common", ordinal, message.EventId, message.GetType().FullName!,
                    Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message, message.GetType()))),
                    origin == ProjectionFactOrigin.AuthoritativeFrozen ? ProjectionImportKind.AuthoritativeFrozen : ProjectionImportKind.DerivedReconciliation));
            if (message is ScopeReferenceChangedV1 scope) await scopeHandler.HandleAsync(scope); else await currencyHandler.HandleAsync((BootstrapReferenceChangedV1)message);
        }
        // Attractive old cached state is never expected evidence and never an actual new-epoch input.
        db.Add(new ControllingReference { Id = currency, TenantId = tenant, CompanyId = Guid.Empty, GenerationId = oldGeneration, Kind = "Currency",
            Code = "POISON", Name = "Poison", Version = 999, IsActive = false, SourceTimestamp = sourceAudit, SnapshotJson = "bad cached projection" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var expected = new ControllingExpectedProjectionBuilder(feed); var actual = new ControllingActualProjectionReader(store, context);
        var readScope = new ProjectionExecutionScope(binding.ConsumerOwner, tenant, Guid.Empty, generation, ProjectionExecutionKind.DerivedExportReconciliation,
            operation, 4, AllCompanies: true);
        context.Current = readScope;
        int checks = 0;
        void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; Console.WriteLine("PASS canonical " + label); }
        var services = new ServiceCollection().AddControllingSetup();
        Check(services.Any(x => x.ServiceType == typeof(IOwnerExpectedProjectionBuilder) && x.ImplementationType == typeof(ControllingExpectedProjectionBuilder)) &&
            services.Any(x => x.ServiceType == typeof(IOwnerActualProjectionReader) && x.ImplementationType == typeof(ControllingActualProjectionReader)), "two canonical services registered, no capability implied");
        store.Queries.Clear(); commands.Reset();
        var wanted = await expected.BuildAsync(dataset); var observed = await actual.ReadAsync(binding);
        Check(wanted == observed && wanted.RowCount == 213, "two actual handlers match independent expected typed reconstruction over 12-source union");
        Check(store.Queries.All(x => x == typeof(ControllingReference)) && commands.Limits.Count == 3 && commands.Limits.All(x => x == 100),
            "actual own-only readonly keyset100 bounded beyond100 allcompany rows");
        Check(feed.Types.Distinct().Count() == 2 && feed.Types.All(x => x == typeof(ScopeReferenceChangedV1) || x == typeof(BootstrapReferenceChangedV1)), "expected consumes only own closed source contracts, no projections/receipts/caches");
        Check(await db.Set<ControllingReference>().CountAsync(x => x.GenerationId == generation && x.Kind == "Currency" && x.CompanyId == Guid.Empty) == 1 &&
            await db.Set<ControllingReference>().CountAsync(x => x.GenerationId == generation && x.Id == siteIds[0]) == 2, "global currency one row, duplicate site IDs remain company exact");
        var target = await db.Set<ControllingReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == first.CompanyId && x.Id == first.Id);
        Check(target.Code == "DERIVED" && target.TimeZoneId == "Europe/Paris" && target.IsDeleted && target.Version == 7 && target.SourceTimestamp == sourceAudit,
            "equal derived sealed override retains source pins and actual original facets");
        Check((await db.Set<ControllingReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == first.CompanyId && x.Id == siteIds[1])).Version == 8,
            "postfreeze delta advances while lower source versions ignored");
        db.ChangeTracker.Clear();
        async Task Corrupt(Action<ControllingReference> change, string label, Guid? targetId = null, Guid? targetCompany = null)
        {
            var row = await db.Set<ControllingReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == (targetCompany ?? first.CompanyId) && x.Id == (targetId ?? first.Id));
            var saved = db.Entry(row).CurrentValues.Clone(); change(row); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            bool detected;
            try { detected = await actual.ReadAsync(binding) != wanted; } catch (InvalidOperationException) { detected = true; } catch (JsonException) { detected = true; }
            Check(detected && await expected.BuildAsync(dataset) == wanted, label + "; independent expected unchanged");
            var restore = await db.Set<ControllingReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == (targetCompany ?? first.CompanyId) && x.Id == (targetId ?? first.Id));
            db.Entry(restore).CurrentValues.SetValues(saved); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        }
        await Corrupt(x => x.SnapshotJson = "invalid JSON", "corrupt SnapshotJson detected");
        await Corrupt(x => x.Kind = "StatusInvented", "unsupported kind/status detected without inventing contract fields");
        await Corrupt(x => x.Version = 999, "SourceVersion999 detected");
        await Corrupt(x => x.Code = "CORRUPT", "stored code facet detected");
        await Corrupt(x => x.TimeZoneId = "Pacific/Auckland", "stored timezone facet detected");
        await Corrupt(x => x.IsDeleted = false, "stored tombstone detected");
        await Corrupt(x => x.IsActive = true, "stored eligibility detected");
        await Corrupt(x => x.SourceTimestamp = sourceAudit.AddDays(9), "source audit corruption detected");
        await Corrupt(x => x.CurrencyId = Guid.NewGuid(), "company default currency facet detected", first.CompanyId, first.CompanyId);
        await Corrupt(x => x.SnapshotJson = JsonSerializer.Serialize(JsonSerializer.Deserialize<BootstrapReferenceChangedV1>(x.SnapshotJson)! with { DecimalPlaces = 9 }),
            "actual currency symbol/precision JSON facet detected", currency, Guid.Empty);
        var missing = await db.Set<ControllingReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == first.CompanyId && x.Id == first.Id);
        db.Remove(missing); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) != wanted && await expected.BuildAsync(dataset) == wanted, "missing actual row detected without expected self-count");
        db.Add(missing); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var extra = new ControllingReference { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = first.CompanyId, GenerationId = generation,
            Kind = "Site", Code = "EXTRA", Name = "Extra", Version = 1, IsActive = true, SourceTimestamp = sourceAudit };
        extra.SnapshotJson = JsonSerializer.Serialize(new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = sourceAudit, TenantId = tenant, CompanyId = extra.CompanyId,
            Id = extra.Id, Kind = "Site", Code = extra.Code, Name = extra.Name, Version = 1, IsActive = true });
        db.Add(extra); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) != wanted && await expected.BuildAsync(dataset) == wanted, "extra actual row detected independently");
        db.Remove(extra); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var local = await db.Set<ControllingReference>().SingleAsync(x => x.GenerationId == generation && x.CompanyId == first.CompanyId && x.Id == first.Id);
        local.ObservedAt = local.CreatedAt = local.ModifiedAt = DateTimeOffset.UtcNow; local.CreatedBy = local.ModifiedBy = Guid.NewGuid();
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) == wanted, "local observation/actor/timestamps excluded from canonical digest");
        foreach (var invalid in new ProjectionExecutionScope?[] { null, readScope with { Kind = ProjectionExecutionKind.StandbyReplay },
            readScope with { AllCompanies = false }, readScope with { Owner = "Other" }, readScope with { TenantId = Guid.NewGuid() },
            readScope with { GenerationId = oldGeneration }, readScope with { OperationId = Guid.NewGuid() }, readScope with { ClaimNumber = 5 } })
        {
            context.Current = invalid; store.Queries.Clear();
            try { await actual.ReadAsync(binding); throw new Exception("Missing actual scope rejection"); }
            catch (InvalidOperationException) { Check(store.Queries.Count == 0, "actual invalid binding scope rejects before query"); }
        }
        context.Current = readScope;
        var firstEntry = (FrozenProjectionFact<ScopeReferenceChangedV1>)feed.Entries[0];
        foreach (var bad in new[] { firstEntry with { SealId = Guid.Empty }, firstEntry with { PayloadDigest = new string('0', 64) },
            firstEntry with { SourceAlias = "Other" }, firstEntry with { Position = -1 }, firstEntry with { Fact = firstEntry.Fact with { Version = 0 } } })
        {
            feed.Entries[0] = bad;
            try { await expected.BuildAsync(dataset); throw new Exception("Missing source evidence rejection"); }
            catch (InvalidOperationException) { Check(true, "unsealed/tampered/unordered/unknown source evidence rejected"); }
        }
        feed.Entries[0] = firstEntry;
        using (var cancel = new CancellationTokenSource())
        {
            cancel.Cancel(); store.Queries.Clear();
            try { await actual.ReadAsync(binding, cancel.Token); throw new Exception("Missing actual cancellation"); }
            catch (OperationCanceledException) { Check(store.Queries.Count == 0, "actual precancellation before query"); }
        }
        using (var cancel = new CancellationTokenSource())
        {
            store.Queries.Clear();
            store.OnQuery = () => { if (store.Queries.Count == 2) cancel.Cancel(); };
            try { await actual.ReadAsync(binding, cancel.Token); throw new Exception("Missing bounded actual cancellation"); }
            catch (OperationCanceledException) { Check(store.Queries.Count == 2, "actual cancellation between bounded100 keyset pages"); }
            store.OnQuery = null;
        }
        using (var cancel = new CancellationTokenSource())
        {
            feed.OnRead = () => cancel.Cancel();
            try { await expected.BuildAsync(dataset, cancel.Token); throw new Exception("Missing source cancellation"); }
            catch (OperationCanceledException) { Check(true, "expected cancellation checked between publisher facts"); }
            feed.OnRead = null;
        }
        Check(store.Publishes == 0 && await db.Set<ControllingReference>().CountAsync(x => x.GenerationId == oldGeneration && x.Version == 999) == 1,
            "canonical checks never publish/master mutate and old corrupt projection remains separate");
        Console.WriteLine($"Controlling canonical verification: {checks} assertions passed; disposable SQLite only.");
    }
}
internal sealed class CanonicalFacts : IFrozenProjectionFactReader
{
    public List<object> Entries { get; } = [];
    public List<Type> Types { get; } = [];
    public Action? OnRead { get; set; }
    public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,
        [EnumeratorCancellation] CancellationToken ct = default) where T : class
    {
        Types.Add(typeof(T));
        foreach (var entry in Entries.OfType<FrozenProjectionFact<T>>())
        { ct.ThrowIfCancellationRequested(); OnRead?.Invoke(); yield return entry; await Task.CompletedTask; }
    }
}
internal sealed class CanonicalStore(DerivedDb db) : IModuleStore<FinanceControllingModule>
{
    public List<Type> Queries { get; } = [];
    public int Publishes { get; private set; }
    public Action? OnQuery { get; set; }
    public IQueryable<T> Query<T>() where T : class { Queries.Add(typeof(T)); OnQuery?.Invoke(); return db.Set<T>(); }
    public void Add<T>(T entity) where T : class => db.Add(entity);
    public void Remove<T>(T entity) where T : class => throw new Exception("Unexpected remove");
    public async Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try { var result = await action(ct); await tx.CommitAsync(ct); db.ChangeTracker.Clear(); return result; }
        catch { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); throw; }
    }
    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
    public Task PublishAsync(IIntegrationEvent e, CancellationToken ct = default) { Publishes++; throw new Exception("No canonical/standby publisher side effects"); }
}
