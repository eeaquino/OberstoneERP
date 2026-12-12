using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

internal static class EqualVersionVerification
{
    public static async Task RunAsync()
    {
        int checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; Console.WriteLine("PASS equality " + name); }
        foreach (var kind in new[] { "Currency", "Company", "Site" })
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await using var db = new DerivedDb(new DbContextOptionsBuilder<DerivedDb>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();
            var tenant = Guid.NewGuid(); var company = kind == "Currency" ? Guid.Empty : Guid.NewGuid();
            var id = kind == "Company" ? company : Guid.NewGuid();
            var old = Guid.NewGuid(); var current = Guid.NewGuid();
            var audit = new DateTime(2021, 2, 3, 4, 5, 6, DateTimeKind.Utc);
            var owner = "Finance.Controlling";
            var store = new HandlerStore(db); var context = new DerivedContext();
            var currencyHandler = new ControllingCurrencyReferenceHandler(store, context);
            var scopeHandler = new ControllingScopeReferenceHandler(store, context);
            IIntegrationEvent Message(Guid? eventId = null, long version = 17) => kind == "Currency"
                ? new BootstrapReferenceChangedV1 { EventId = eventId ?? Guid.NewGuid(), Timestamp = audit, TenantId = tenant,
                    CompanyId = company, Id = id, Version = version, Kind = kind, Code = "USD", Name = "Dollar", IsActive = true, IsDeleted = false }
                : new ScopeReferenceChangedV1 { EventId = eventId ?? Guid.NewGuid(), Timestamp = audit, TenantId = tenant,
                    CompanyId = company, Id = id, Version = version, Kind = kind, Code = "NEW", Name = "New", IsActive = true, IsDeleted = false };
            Task Handle(IIntegrationEvent m) => m is BootstrapReferenceChangedV1 c ? currencyHandler.HandleAsync(c) : scopeHandler.HandleAsync((ScopeReferenceChangedV1)m);
            ProjectionExecutionScope Scope(IIntegrationEvent m, Guid generation, ProjectionImportKind importKind = ProjectionImportKind.AuthoritativeFrozen)
                => new(owner, tenant, company, generation, ProjectionExecutionKind.StandbyReplay, Guid.NewGuid(), 3,
                    Import: new ProjectionImportProvenance(Guid.NewGuid(), "Finance.Common", 2, m.EventId, m.GetType().FullName!,
                        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(m, m.GetType()))), importKind));
            void Seed(Guid generation, long version = 17) => db.Add(new ControllingReference { Id = id, TenantId = tenant, CompanyId = company,
                GenerationId = generation, Kind = kind, Version = version, IsActive = false, IsDeleted = true, CreatedAt = audit, ModifiedAt = audit, ObservedAt = audit });
            Seed(old); Seed(current); Seed(ProjectionGenerations.Legacy);
            db.Add(new CostCenter { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company == Guid.Empty ? Guid.NewGuid() : company,
                Code = "PIN", Name = "Pin", Version = 37, CreatedAt = audit, ModifiedAt = audit, IsActive = true, AllowPosting = true });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            var sourceBefore = await SourceSnapshot();
            var oldBefore = await RowSnapshot(old);
            var fact = Message();
            foreach (var mode in new[] { ProjectionImportKind.AuthoritativeFrozen, ProjectionImportKind.DerivedReconciliation })
            {
                var generation = Guid.NewGuid(); Seed(generation); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
                context.Current = Scope(fact, generation, mode);
                await Handle(fact);
                var row = await Row(generation);
                Check(row.Version == 17 && row.IsActive && !row.IsDeleted, $"{kind} {mode} sealed equal snapshot corrects corrupted tombstone");
                var snapshot = await RowSnapshot(generation);
                var saves = store.Saves;
                await Handle(fact);
                Check(await db.Set<ControllingReceipt>().CountAsync(x => x.GenerationId == generation && x.EventId == fact.EventId) == 1 &&
                    await RowSnapshot(generation) == snapshot && store.Saves == saves, $"{kind} {mode} exact fact receipt once per generation/handler");
                var receipt = await db.Set<ControllingReceipt>().AsNoTracking().SingleAsync(x => x.GenerationId == generation);
                Check(receipt.Handler == (kind == "Currency" ? nameof(ControllingCurrencyReferenceHandler) : nameof(ControllingScopeReferenceHandler)),
                    $"{kind} {mode} actual handler-qualified receipt");
                // Even authentic equal-correction provenance never permits a lower source version.
                var newer = Guid.NewGuid(); Seed(newer, 19); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
                context.Current = Scope(fact, newer, mode); var newerBefore = await RowSnapshot(newer);
                await Handle(fact);
                Check(await RowSnapshot(newer) == newerBefore && (await Row(newer)).Version == 19,
                    $"{kind} {mode} stored greater source/tombstone always wins");
            }
            foreach (var name in new[] { "hash", "sourceOwner", "company", "tenant", "event", "contract", "key", "generation", "operation", "claim", "export", "ordinal", "consumerOwner", "importKind", "allCompanies", "plainShadow", "current", "live" })
            {
                var message = Message(); var scope = Scope(message, current);
                context.Current = name switch {
                    "hash" => scope with { Import = scope.Import! with { CanonicalPayloadHash = new string('0', 64) } },
                    "sourceOwner" => scope with { Import = scope.Import! with { SourceOwner = "Inventory.Common" } },
                    "company" => scope with { CompanyId = Guid.NewGuid() },
                    "tenant" => scope with { TenantId = Guid.NewGuid() },
                    "event" => scope with { Import = scope.Import! with { FactEventId = Guid.NewGuid() } },
                    "contract" => scope with { Import = scope.Import! with { ContractName = "Wrong.Contract" } },
                    "generation" => scope with { GenerationId = Guid.Empty },
                    "operation" => scope with { OperationId = Guid.Empty },
                    "claim" => scope with { ClaimNumber = 0 },
                    "export" => scope with { Import = scope.Import! with { ExportId = Guid.Empty } },
                    "ordinal" => scope with { Import = scope.Import! with { FactOrdinal = -1 } },
                    "consumerOwner" => scope with { Owner = "Other.Owner" },
                    "importKind" => scope with { Import = scope.Import! with { Kind = (ProjectionImportKind)99 } },
                    "allCompanies" => scope with { AllCompanies = true },
                    "plainShadow" => scope with { Import = null },
                    "current" => scope with { Kind = ProjectionExecutionKind.CurrentEvent },
                    "live" => null,
                    _ => scope
                };
                if (name == "key")
                    message = message is BootstrapReferenceChangedV1 c ? c with { Code = "TAMPER" } : ((ScopeReferenceChangedV1)message) with { Code = "TAMPER" };
                var unchanged = await RowSnapshot(name == "live" ? ProjectionGenerations.Legacy : current);
                try { await Handle(message); }
                catch (InvalidOperationException) when (name is "company" or "tenant" or "generation" or "consumerOwner") { }
                Check(await RowSnapshot(name == "live" ? ProjectionGenerations.Legacy : current) == unchanged && store.Publishes == 0,
                    $"{kind} {name} cannot authorize equal correction");
            }
            // An actual source-key ID change is also bound by the canonical payload, not just code/name facets.
            var keyMessage = Message(); var alternateId = Guid.NewGuid();
            context.Current = Scope(keyMessage, current);
            if (kind != "Company")
            {
                db.Add(new ControllingReference { Id = alternateId, TenantId = tenant, CompanyId = company, GenerationId = current,
                    Kind = kind, Version = 17, IsDeleted = true, IsActive = false, CreatedAt = audit });
                await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            }
            var alteredKey = keyMessage is BootstrapReferenceChangedV1 keyCurrency
                ? (IIntegrationEvent)(keyCurrency with { Id = alternateId })
                : ((ScopeReferenceChangedV1)keyMessage) with { Id = alternateId };
            try { await Handle(alteredKey); }
            catch (InvalidOperationException) when (kind == "Company") { }
            Check(kind == "Company" ? !(await Row(current)).IsActive :
                !await db.Set<ControllingReference>().AnyAsync(x => x.GenerationId == current && x.Id == alternateId && x.IsActive),
                $"{kind} tampered actual source-key ID cannot authorize equal correction");
            foreach (var mode in new[] { ProjectionExecutionKind.FrozenExport, ProjectionExecutionKind.DerivedExportReconciliation })
            {
                var message = Message(); context.Current = Scope(message, current) with { Kind = mode };
                var writes = store.Transactions;
                try { await Handle(message); throw new Exception("Read-only scope permitted handler write"); }
                catch (InvalidOperationException) { Check(store.Transactions == writes, $"{kind} {mode} read-only rejects BEFORE transaction"); }
            }
            Check(await RowSnapshot(old) == oldBefore && await SourceSnapshot() == sourceBefore && store.Publishes == 0,
                $"{kind} old projections/master version/audit/history/outbox remain unchanged");
            var sharedEvent = Guid.NewGuid();
            // Both handlers may receive one integration event identity; receipts remain handler-separated.
            if (kind == "Site")
            {
                var globalCurrency = Guid.NewGuid(); var generation = Guid.NewGuid();
                db.Add(new ControllingReference { Id = globalCurrency, TenantId = tenant, CompanyId = Guid.Empty, GenerationId = generation,
                    Kind = "Currency", Version = 17, IsDeleted = true, IsActive = false, CreatedAt = audit });
                Seed(generation); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
                var siteFact = Message(sharedEvent);
                var currencyFact = new BootstrapReferenceChangedV1 { EventId = sharedEvent, Timestamp = audit, TenantId = tenant, CompanyId = Guid.Empty,
                    Id = globalCurrency, Version = 17, Kind = "Currency", Code = "USD", Name = "Dollar", IsActive = true };
                context.Current = Scope(siteFact, generation); await scopeHandler.HandleAsync((ScopeReferenceChangedV1)siteFact);
                context.Current = Scope(currencyFact, generation) with { CompanyId = Guid.Empty }; await currencyHandler.HandleAsync(currencyFact);
                await currencyHandler.HandleAsync(currencyFact);
                Check(await db.Set<ControllingReceipt>().CountAsync(x => x.GenerationId == generation && x.EventId == sharedEvent) == 2,
                    "both real handlers retain separate receipts for shared event identity");
            }
            async Task<ControllingReference> Row(Guid g) => await db.Set<ControllingReference>().AsNoTracking()
                .SingleAsync(x => x.TenantId == tenant && x.CompanyId == company && x.GenerationId == g && x.Id == id);
            async Task<string> RowSnapshot(Guid g) => JsonSerializer.Serialize(await Row(g));
            async Task<string> SourceSnapshot() => JsonSerializer.Serialize(await db.Set<CostCenter>().IgnoreQueryFilters().AsNoTracking()
                .Select(x => new { x.Id, x.Version, x.CreatedAt, x.ModifiedAt, x.IsActive, x.IsDeleted, x.AllowPosting }).ToArrayAsync());
        }
        Console.WriteLine($"Controlling equal-version verification: {checks} assertions passed; disposable SQLite only.");
    }
}
internal sealed class HandlerStore(DerivedDb db) : IModuleStore<FinanceControllingModule>
{
    public int Transactions { get; private set; }
    public int Saves { get; private set; }
    public int Publishes { get; private set; }
    public IQueryable<T> Query<T>() where T : class => db.Set<T>();
    public void Add<T>(T entity) where T : class => db.Add(entity);
    public void Remove<T>(T entity) where T : class => throw new Exception("Unexpected removal");
    public async Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        Transactions++;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try { var result = await action(ct); await tx.CommitAsync(ct); db.ChangeTracker.Clear(); return result; }
        catch { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); throw; }
    }
    public async Task SaveChangesAsync(CancellationToken ct = default) { Saves++; await db.SaveChangesAsync(ct); }
    public Task PublishAsync(IIntegrationEvent e, CancellationToken ct = default) { Publishes++; throw new Exception("Standby may not publish or invalidate masters"); }
}
