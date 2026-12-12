using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

internal static class DerivedVerification
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var commands = new ReadCommands();
        await using var db = new DerivedDb(new DbContextOptionsBuilder<DerivedDb>().UseSqlite(connection).AddInterceptors(commands).Options);
        await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid(); var otherTenant = Guid.NewGuid();
        var company = Guid.NewGuid(); var otherCompany = Guid.NewGuid();
        var epoch = Guid.NewGuid(); var oldEpoch = Guid.NewGuid();
        var site = Guid.NewGuid(); var currency = Guid.NewGuid();
        var utc = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        void Reference(Guid t, Guid c, Guid g, string kind, Guid id, bool active, bool deleted = false) =>
            db.Add(new ControllingReference { TenantId = t, CompanyId = c, GenerationId = g, Kind = kind, Id = id,
                Version = 91, IsActive = active, IsDeleted = deleted, CreatedAt = utc, ModifiedAt = utc, ObservedAt = utc });
        foreach (var c in new[] { company, otherCompany })
        {
            Reference(tenant, c, epoch, "Company", c, true);
            Reference(tenant, c, oldEpoch, "Company", c, false);
            Reference(tenant, c, epoch, "Site", site, c == company);
            Reference(tenant, c, oldEpoch, "Site", site, c != company);
        }
        Reference(tenant, Guid.Empty, epoch, "Currency", currency, true);
        Reference(tenant, Guid.Empty, oldEpoch, "Currency", currency, false);
        // These deliberately attractive rows must never satisfy currency evidence.
        var wrongCurrency = Guid.NewGuid();
        Reference(tenant, company, epoch, "Currency", wrongCurrency, true);
        Reference(otherTenant, Guid.Empty, epoch, "Currency", wrongCurrency, true);
        Reference(tenant, Guid.Empty, oldEpoch, "Currency", wrongCurrency, true);
        CostCenter Cost(string code, Guid? c = null) => new() { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = c ?? company,
            Code = code, Name = code, Version = 17, CreatedAt = utc, ModifiedAt = utc.AddDays(1), IsActive = true, AllowPosting = true,
            ValidFrom = utc.AddYears(-3), ValidTo = utc.AddYears(-2) };
        ProfitCenter Profit(string code, Guid? c = null) => new() { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = c ?? company,
            Code = code, Name = code, Version = 23, CreatedAt = utc, ModifiedAt = utc.AddDays(1), IsActive = true, AllowPosting = true,
            ValidFrom = utc.AddYears(-3), ValidTo = utc.AddYears(-2) };
        InternalOrder Order(string code, Guid? c = null) => new() { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = c ?? company,
            OrderNumber = code, Name = code, Version = 29, CreatedAt = utc, ModifiedAt = utc.AddDays(1), IsActive = true, AllowPosting = true,
            CurrencyId = currency, Status = InternalOrderStatus.Locked, PlannedStartDate = utc.AddYears(-3), PlannedEndDate = utc.AddYears(-2) };
        for (var i = 0; i < 103; i++)
        {
            var c = Cost($"C{i}", i % 2 == 0 ? company : otherCompany); c.SiteId = site;
            var p = Profit($"P{i}", i % 2 == 0 ? company : otherCompany); p.SiteId = site;
            var o = Order($"O{i}", i % 2 == 0 ? company : otherCompany); o.SiteId = site;
            if (i % 9 == 0) { c.IsDeleted = p.IsDeleted = o.IsDeleted = true; c.DeletedAt = p.DeletedAt = o.DeletedAt = utc.AddDays(2); }
            if (i % 11 == 0) c.IsActive = p.IsActive = o.IsActive = false;
            if (i % 13 == 0) c.AllowPosting = p.AllowPosting = o.AllowPosting = false;
            db.AddRange(c, p, o);
        }
        var parent = Cost("ParentNoPosting"); parent.AllowPosting = false; parent.Version = (long)int.MaxValue + 12;
        var child = Cost("Child"); child.ParentCostCenterId = parent.Id;
        var deadParent = Profit("RetiredParent"); deadParent.IsDeleted = true; deadParent.DeletedAt = utc.AddDays(2);
        var deadChild = Profit("RetiredChild"); deadChild.ParentProfitCenterId = deadParent.Id;
        var crossChild = Cost("CrossCompanyChild", otherCompany); crossChild.ParentCostCenterId = parent.Id;
        var responsible = Order("ResponsibleBlocked"); responsible.ResponsibleCostCenterId = parent.Id;
        var settlement = Order("SettlementBlocked"); settlement.SettlementCostCenterId = parent.Id;
        var noCurrency = Order("NoCurrency"); noCurrency.CurrencyId = wrongCurrency;
        var noSite = Cost("MissingSite"); noSite.SiteId = Guid.NewGuid();
        var noCompany = Cost("MissingCompany", Guid.NewGuid());
        var foreign = Cost("Foreign"); foreign.TenantId = otherTenant;
        db.AddRange(parent, child, deadParent, deadChild, crossChild, responsible, settlement, noCurrency, noSite, noCompany, foreign);
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var store = new DerivedStore(db);
        var request = new FrozenExportRequest(Guid.NewGuid(), Guid.NewGuid(), tenant, "Finance.Controlling", epoch, 7, 17);
        var trusted = new ProjectionExecutionScope(request.Owner, tenant, Guid.Empty, epoch,
            ProjectionExecutionKind.DerivedExportReconciliation, request.OperationId, request.ClaimNumber, AllCompanies: true);
        var context = new DerivedContext { Current = trusted };
        var exporter = new ControllingFrozenDerivedReferenceExporter(store, context);
        int count = 0;
        void Check(bool value, string name) { if (!value) throw new Exception(name); count++; Console.WriteLine("PASS derived " + name); }
        async Task Reject(FrozenExportRequest r, ProjectionExecutionScope? scope, string name)
        {
            context.Current = scope; store.Queries.Clear();
            try { await exporter.ExportAsync(r, new Capture(), default); }
            catch (InvalidOperationException e) when (e.Message.StartsWith("FrozenSourceUnknown:"))
            { Check(store.Queries.Count == 0 && store.Writes == 0, name + " before ANY query/write"); return; }
            throw new Exception("Missing scope rejection " + name);
        }
        var registrations = new ServiceCollection().AddControllingSetup();
        Check(registrations.Any(x => x.ServiceType == typeof(IFrozenDerivedReferenceExporter) && x.ImplementationType == typeof(ControllingFrozenDerivedReferenceExporter)) &&
            registrations.Count(x => x.ServiceType == typeof(IFrozenReferenceExporter)) == 1, "distinct derived DI, no implied authoritative capability");
        Check(exporter.ContractTypes.SequenceEqual(new[] { typeof(DimensionReferenceChangedV1) }) && exporter.Owner == request.Owner, "closed original publisher contract manifest");
        Check(((IFrozenDerivedReferenceExporter)exporter).ReadDependencies.SequenceEqual(new[] {
            new FrozenProjectionReadDependency("Finance.Common", typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1).FullName!, ProjectionImportKind.AuthoritativeFrozen),
            new FrozenProjectionReadDependency("Finance.Common", typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1).FullName!, ProjectionImportKind.AuthoritativeFrozen)
        }), "instance SPI closed minimum AUTH dependencies exactly match actual Company/Site/Currency readiness queries; own parents excluded");
        var before = await Snapshot(); commands.Reset();
        var result = new Capture(); await exporter.ExportAsync(request, result, default);
        var facts = result.Rows.Select(x => (DimensionReferenceChangedV1)x.Fact).ToArray();
        DimensionReferenceChangedV1 Fact(string code) => facts.Single(x => x.Code == code);
        Check(facts.Length == 319 && facts.All(x => x.TenantId == tenant), "bounded all-state >100 each-kind masters across companies; tenant exact");
        Check(facts.Where(x => x.Code is "C2" or "P2" or "O2").All(x => x.IsActive), "NEW epoch wins despite inverse OLD inactive corruption");
        Check(facts.Where(x => x.Code is "C1" or "P1" or "O1").All(x => !x.IsActive), "same site ID in another company cannot satisfy readiness");
        Check(Fact("NoCurrency").IsActive == false, "currency must be tenant exact company-zero NEW generation");
        Check(!Fact("MissingSite").IsActive && !Fact("MissingCompany").IsActive, "missing NEW foreign refs fail readiness, not invented source Unknown");
        Check(Fact("Child").IsActive && Fact("Child").ParentId == parent.Id && !Fact("ParentNoPosting").IsActive, "parent active rule does not invent AllowPosting requirement");
        Check(!Fact("CrossCompanyChild").IsActive, "own parent company scope exact");
        Check(!Fact("RetiredChild").IsActive && Fact("RetiredParent").IsDeleted, "retired own parent blocks child and tombstone retained");
        Check(!Fact("ResponsibleBlocked").IsActive && !Fact("SettlementBlocked").IsActive, "responsible/settlement own masters require AllowPosting");
        Check(Fact("O2").IsActive && Fact("O2").EffectiveTo == DateOnly.FromDateTime(utc.AddYears(-2)), "locked status and historical effectivity preserved, no invented business rules");
        Check(facts.All(x => x.EventId == Guid.Empty && x.Timestamp.Offset == TimeSpan.Zero) && Fact("RetiredParent").Timestamp.UtcDateTime == utc.AddDays(2), "root event placeholder and exact source UTC deletion audit");
        Check(result.Rows.All(x => x.Version == ((DimensionReferenceChangedV1)x.Fact).Version) && Fact("ParentNoPosting").Version == parent.Version, "positive exact source version, not foreign projection version");
        Check(facts.All(x => !x.IsDeleted || !x.IsActive), "tombstones never active");
        Check(commands.Limits.Count >= 21 && commands.Limits.All(x => x is > 0 and <= 17), "source keyset pages bounded 1..100");
        Check(result.Rows.Select(x => x.Key).Distinct().Count() == facts.Length && result.Rows.All(x => x.Key == $"{((DimensionReferenceChangedV1)x.Fact).Kind}/{((DimensionReferenceChangedV1)x.Fact).Id:N}"), "stable kind/GUID source key set");
        Check(before == await Snapshot() && store.Writes == 0 && !db.ChangeTracker.HasChanges(), "masters/raw flags/audit/versions/projections/receipts immutable; zero write/save/publish");
        Check(store.Queries.All(x => x == typeof(CostCenter) || x == typeof(ProfitCenter) || x == typeof(InternalOrder) || x == typeof(ControllingReference)), "no foreign implementation, eventlog/outbox/consume DTO source");
        var second = new Capture(); await exporter.ExportAsync(request with { ChunkSize = 100 }, second, default);
        Check(JsonSerializer.Serialize(result.Rows.Select(x => new { x.Key, x.Version, Fact = (DimensionReferenceChangedV1)x.Fact })) ==
            JsonSerializer.Serialize(second.Rows.Select(x => new { x.Key, x.Version, Fact = (DimensionReferenceChangedV1)x.Fact })), "deterministic page-independent typed output");
        var definition = new Capture(); await new ControllingFrozenReferenceExporter(store).ExportAsync(request, definition, default);
        Check(((DimensionReferenceChangedV1)definition.Rows.Single(x => ((DimensionReferenceChangedV1)x.Fact).Code == "MissingSite").Fact).IsActive,
            "authoritative exporter still raw definition, not derived readiness");
        foreach (var pair in new (FrozenExportRequest, ProjectionExecutionScope?, string)[] {
            (request, null, "absent trusted scope"),
            (request, trusted with { Kind = ProjectionExecutionKind.FrozenExport }, "normal frozen mode"),
            (request, trusted with { Kind = ProjectionExecutionKind.StandbyReplay }, "writable standby mode"),
            (request, trusted with { Kind = ProjectionExecutionKind.CurrentEvent }, "writable current mode"),
            (request, trusted with { AllCompanies = false }, "company-restricted scope"),
            (request, trusted with { CompanyId = company }, "nonzero all-company scope"),
            (request, trusted with { Owner = "Other" }, "scope owner"),
            (request, trusted with { TenantId = otherTenant }, "scope tenant"),
            (request, trusted with { OperationId = Guid.NewGuid() }, "scope operation"),
            (request, trusted with { ClaimNumber = 8 }, "scope claim"),
            (request, trusted with { GenerationId = oldEpoch }, "scope generation"),
            (request with { Owner = "Other" }, trusted, "request owner"),
            (request with { OperationId = Guid.Empty }, trusted, "empty operation"),
            (request with { ExportId = Guid.Empty }, trusted, "empty export"),
            (request with { TenantId = Guid.Empty }, trusted, "empty tenant"),
            (request with { GenerationId = Guid.Empty }, trusted, "empty generation"),
            (request with { GenerationId = ProjectionGenerations.Legacy }, trusted with { GenerationId = ProjectionGenerations.Legacy }, "legacy not NEW root generation"),
            (request with { ClaimNumber = 0 }, trusted, "invalid claim"),
            (request with { ChunkSize = 0 }, trusted, "zero chunk"),
            (request with { ChunkSize = 101 }, trusted, "overbound chunk") })
            await Reject(pair.Item1, pair.Item2, pair.Item3);
        context.Current = trusted;
        using (var cancel = new CancellationTokenSource())
        {
            cancel.Cancel(); store.Queries.Clear();
            try { await exporter.ExportAsync(request, new Capture(), cancel.Token); throw new Exception("Missing cancellation"); }
            catch (OperationCanceledException) { Check(store.Queries.Count == 0, "pre-cancellation before query"); }
        }
        using (var cancel = new CancellationTokenSource())
        {
            var sink = new Capture(() => cancel.Cancel());
            try { await exporter.ExportAsync(request, sink, cancel.Token); throw new Exception("Missing cancellation"); }
            catch (OperationCanceledException) { Check(sink.Rows.Count == 1 && store.Writes == 0, "cancellation between facts"); }
        }
        async Task Unknown(string name)
        {
            try { await exporter.ExportAsync(request, new Capture(), default); }
            catch (InvalidOperationException e) when (e.Message.StartsWith("FrozenSourceUnknown:")) { Check(store.Writes == 0, name); return; }
            throw new Exception("Missing source-unknown rejection");
        }
        store.Queries.Clear(); store.SuppressReload = true;
        await Unknown("missing full own source reload fails Unknown, not fabricated fact");
        store.SuppressReload = false;
        await db.Set<CostCenter>().IgnoreQueryFilters().Where(x => x.Id == parent.Id).ExecuteUpdateAsync(x => x.SetProperty(r => r.Version, 0L));
        await Unknown("nonpositive own source/parent pin fails Unknown, never repaired");
        await db.Set<CostCenter>().IgnoreQueryFilters().Where(x => x.Id == parent.Id).ExecuteUpdateAsync(x => x.SetProperty(r => r.Version, parent.Version).SetProperty(r => r.CreatedAt, default(DateTime)).SetProperty(r => r.ModifiedAt, (DateTime?)null));
        await Unknown("missing authoritative audit fails Unknown, not clock Now");
        Console.WriteLine($"Frozen derived controlling verification: {count} assertions passed; disposable SQLite only.");

        async Task<string> Snapshot() => JsonSerializer.Serialize(new {
            Costs = await db.Set<CostCenter>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.TenantId, x.CompanyId, x.IsActive, x.AllowPosting, x.IsDeleted, x.CreatedAt, x.ModifiedAt, x.DeletedAt, x.ParentCostCenterId, x.ValidFrom, x.ValidTo }).ToArrayAsync(),
            Profits = await db.Set<ProfitCenter>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.IsActive, x.AllowPosting, x.IsDeleted, x.CreatedAt, x.ModifiedAt, x.DeletedAt }).ToArrayAsync(),
            Orders = await db.Set<InternalOrder>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.IsActive, x.AllowPosting, x.IsDeleted, x.CreatedAt, x.ModifiedAt, x.DeletedAt, x.Status }).ToArrayAsync(),
            References = await db.Set<ControllingReference>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.CompanyId).ThenBy(x => x.GenerationId).ThenBy(x => x.Id).ToArrayAsync(),
            ReceiptCount = await db.Set<ControllingReceipt>().CountAsync()
        });
    }
}
internal sealed class DerivedContext : IProjectionExecutionContext { public ProjectionExecutionScope? Current { get; set; } }
internal sealed class DerivedDb(DbContextOptions<DerivedDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.AddControllingSetupEntities();
        m.Entity<CostCenter>().HasQueryFilter(x => !x.IsDeleted);
        m.Entity<ProfitCenter>().HasQueryFilter(x => !x.IsDeleted);
        m.Entity<InternalOrder>().HasQueryFilter(x => !x.IsDeleted);
    }
}
internal sealed class DerivedStore(DerivedDb db) : IModuleStore<FinanceControllingModule>
{
    public List<Type> Queries { get; } = [];
    public int Writes { get; private set; }
    public bool SuppressReload { get; set; }
    public IQueryable<T> Query<T>() where T : class
    {
        Queries.Add(typeof(T));
        if (SuppressReload && typeof(T) == typeof(CostCenter) && Queries.Count(x => x == typeof(T)) > 1)
            return db.Set<T>().Where(x => false);
        return db.Set<T>();
    }
    public void Add<T>(T e) where T : class { Writes++; throw new Exception("Read-only derived export"); }
    public void Remove<T>(T e) where T : class { Writes++; throw new Exception("Read-only derived export"); }
    public Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> f, CancellationToken ct = default) { Writes++; throw new Exception("Read-only derived export"); }
    public Task SaveChangesAsync(CancellationToken ct = default) { Writes++; throw new Exception("Read-only derived export"); }
    public Task PublishAsync(IIntegrationEvent e, CancellationToken ct = default) { Writes++; throw new Exception("Read-only derived export"); }
}
