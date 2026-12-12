using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Setup;

internal static class StorageAuditPrecisionVerification
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = new PrecisionDb(new DbContextOptionsBuilder<PrecisionDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var generation = Guid.NewGuid();
        var binding = new ProjectionDatasetBinding(Guid.NewGuid(), Guid.NewGuid(), tenant, generation, new string('A', 64), 10,
            "Finance.Controlling", new string('B', 64), 2);
        var audit = new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.FromMinutes(330)).AddTicks(1234567);
        var scope = new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit, TenantId = tenant, CompanyId = company,
            Id = Guid.NewGuid(), Version = 7, Kind = "Site", Code = "PRECISE", Name = "Precise", TimeZoneId = "Asia/Kolkata", IsActive = true };
        var currency = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), Timestamp = audit.ToOffset(TimeSpan.FromHours(-3)),
            TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Version = 5, Kind = "Currency", Code = "USD", Name = "Dollar", IsActive = true, DecimalPlaces = 2 };
        var feed = new CanonicalFacts();
        void Add<T>(T message, string alias) where T : class => feed.Entries.Add(new FrozenProjectionFact<T>(message,
            ProjectionFactOrigin.AuthoritativeFrozen, 1, alias, Guid.NewGuid(), Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message)))));
        Add(scope, "Scope"); Add(currency, "Bootstrap");
        var dataset = new ProjectionFactDataset(binding, ControllingExpectedProjectionBuilder.Sources, 10);
        var context = new DerivedContext(); var store = new PrecisionStore(db);
        ProjectionExecutionScope Import(IIntegrationEvent message, Guid c) => new(binding.ConsumerOwner, tenant, c, generation,
            ProjectionExecutionKind.StandbyReplay, binding.OperationId, binding.ClaimNumber, Import: new(Guid.NewGuid(), "Finance.Common", 1,
                message.EventId, message.GetType().FullName!, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message, message.GetType()))),
                ProjectionImportKind.AuthoritativeFrozen));
        context.Current = Import(scope, company); await new ControllingScopeReferenceHandler(store, context).HandleAsync(scope);
        context.Current = Import(currency, Guid.Empty); await new ControllingCurrencyReferenceHandler(store, context).HandleAsync(currency);
        db.ChangeTracker.Clear();
        context.Current = new(binding.ConsumerOwner, tenant, Guid.Empty, generation, ProjectionExecutionKind.DerivedExportReconciliation,
            binding.OperationId, binding.ClaimNumber, AllCompanies: true);
        var expected = new ControllingExpectedProjectionBuilder(feed); var actual = new ControllingActualProjectionReader(store, context);
        int checks = 0;
        void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; Console.WriteLine("PASS precision " + label); }
        var siteRow = await db.Set<ControllingReference>().AsNoTracking().SingleAsync(x => x.Id == scope.Id);
        Check(audit.Ticks % 1000 != 0 && siteRow.SourceTimestamp.Ticks % 1000 == 0 && siteRow.SourceTimestamp != audit &&
            ProjectionCanonicalEvidence.StorageAuditPrecision(siteRow.SourceTimestamp) == ProjectionCanonicalEvidence.StorageAuditPrecision(audit),
            "real EF DateTimeOffsetToBinaryConverter persist/reload truncates to100us, not mocked precision");
        var originalJson = JsonSerializer.Serialize(scope); var originalHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(originalJson)));
        Check(siteRow.SnapshotJson == originalJson && JsonSerializer.Deserialize<ScopeReferenceChangedV1>(siteRow.SnapshotJson)!.Timestamp == audit &&
            siteRow.SnapshotJson.Contains("1234567"), "original7digit snapshot timestamp unchanged despite storage conversion");
        var wanted = await expected.BuildAsync(dataset);
        Check(await actual.ReadAsync(binding) == wanted && wanted.RowCount == 2, "both actual handlers under real binary conversion equal independent expected canonical evidence");
        var offsetRow = await db.Set<ControllingReference>().SingleAsync(x => x.Id == scope.Id);
        offsetRow.SourceTimestamp = offsetRow.SourceTimestamp.ToOffset(TimeSpan.FromHours(-5)); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Check(await actual.ReadAsync(binding) == wanted && await expected.BuildAsync(dataset) == wanted, "same UTC instant with different stored offset is canonically equivalent");
        var before = await db.Set<ControllingReference>().AsNoTracking().SingleAsync(x => x.Id == scope.Id);
        foreach (var ticks in new[] { 1000L, 2000L })
        {
            var corrupt = await db.Set<ControllingReference>().SingleAsync(x => x.Id == scope.Id);
            corrupt.SourceTimestamp = before.SourceTimestamp.AddTicks(ticks); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            bool rejected;
            try { rejected = await actual.ReadAsync(binding) != wanted; } catch (InvalidOperationException) { rejected = true; }
            Check(rejected && await expected.BuildAsync(dataset) == wanted, $"source audit tamper{ticks}ticks(100us+) rejected with expected unchanged");
        }
        var restore = await db.Set<ControllingReference>().SingleAsync(x => x.Id == scope.Id);
        restore.SourceTimestamp = before.SourceTimestamp; await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var final = await db.Set<ControllingReference>().AsNoTracking().SingleAsync(x => x.Id == scope.Id);
        Check(final.SnapshotJson == originalJson && Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(final.SnapshotJson))) == originalHash &&
            final.Version == scope.Version && store.Publishes == 0 && await actual.ReadAsync(binding) == wanted,
            "exact snapshot bytes/hash/sourceVersion preserved; no publish/clock repair");
        Console.WriteLine($"Controlling storage audit precision verification: {checks} assertions passed; real EF binary converter, disposable SQLite only.");
    }
}
internal sealed class PrecisionDb(DbContextOptions<PrecisionDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddControllingSetupEntities();
        model.Entity<ControllingReference>().Property(x => x.SourceTimestamp).HasConversion(new DateTimeOffsetToBinaryConverter());
    }
}
internal sealed class PrecisionStore(PrecisionDb db) : IModuleStore<FinanceControllingModule>
{
    public int Publishes { get; private set; }
    public IQueryable<T> Query<T>() where T : class => db.Set<T>();
    public void Add<T>(T entity) where T : class => db.Add(entity);
    public void Remove<T>(T entity) where T : class => throw new Exception("Unexpected remove");
    public async Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try { var result = await action(ct); await tx.CommitAsync(ct); db.ChangeTracker.Clear(); return result; }
        catch { await tx.RollbackAsync(ct); db.ChangeTracker.Clear(); throw; }
    }
    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default) { Publishes++; throw new Exception("Readonly/standby path published"); }
}
