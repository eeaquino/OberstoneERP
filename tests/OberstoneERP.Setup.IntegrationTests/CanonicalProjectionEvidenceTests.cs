using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Actual SQLite owner reference handlers plus independent immutable publisher fixtures.
/// These are finite owner checks, not certification of a missing ROOT dataset/progress bridge.</summary>
public sealed class CanonicalProjectionEvidenceTests
{
    private static readonly DateTimeOffset Stamp = new(2025, 4, 5, 6, 7, 8, TimeSpan.Zero);
    private static string Hash<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    private sealed class Database(DbContextOptions<Database> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            ProjectionModel.ConfigureProjection(model.Entity<InventoryScopeReference>(), "Scope");
            ProjectionModel.ConfigureProjection(model.Entity<InventoryPartReference>(), "Part");
        }
    }
    private sealed class Execution : IProjectionExecutionContext { public ProjectionExecutionScope? Current { get; set; } }
    private sealed class Store(Database db, Execution execution) : IModuleStore<InventoryCommonModule>
    {
        public IQueryable<T> Query<T>() where T : class
        {
            var scope = execution.Current!;
            var query = db.Set<T>().Where(x => EF.Property<Guid>(x, "TenantId") == scope.TenantId &&
                EF.Property<Guid>(x, "GenerationId") == scope.GenerationId);
            return scope.AllCompanies ? query : query.Where(x => EF.Property<Guid>(x, "CompanyId") == scope.CompanyId);
        }
        public void Add<T>(T entity) where T : class { ((ProjectionEntity)(object)entity).GenerationId = execution.Current!.GenerationId; db.Add(entity); }
        public void Remove<T>(T entity) where T : class => throw new InvalidOperationException("No business deletion.");
        public Task<TResult> WriteAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default) => action(ct);
        public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default) => throw new InvalidOperationException("No outbox effects.");
        public async Task SaveChangesAsync(CancellationToken ct = default) => await db.SaveChangesAsync(ct);
    }
    private sealed class Facts : IFrozenProjectionFactReader
    {
        private readonly FrozenProjectionFact<ScopeReferenceChangedV1>[] scopes;
        private readonly FrozenProjectionFact<PartChangedV1>[] parts;
        public Facts(IEnumerable<FrozenProjectionFact<ScopeReferenceChangedV1>> scopes, IEnumerable<FrozenProjectionFact<PartChangedV1>> parts)
        { this.scopes = scopes.ToArray(); this.parts = parts.ToArray(); }
        public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,
            [EnumeratorCancellation] CancellationToken ct = default) where T : class
        {
            Assert.InRange(dataset.BatchSize, 1, 100);
            var items = typeof(T) == typeof(ScopeReferenceChangedV1) ? scopes.Cast<object>() :
                typeof(T) == typeof(PartChangedV1) ? parts.Cast<object>() : throw new InvalidOperationException("Not whitelisted.");
            foreach (var item in items) { ct.ThrowIfCancellationRequested(); await Task.Yield(); yield return (FrozenProjectionFact<T>)item; }
        }
    }
    private static FrozenProjectionFact<T> Frozen<T>(T fact, string alias, long position,
        ProjectionFactOrigin origin = ProjectionFactOrigin.AuthoritativeFrozen) where T : class =>
        new(fact, origin, position, alias, origin == ProjectionFactOrigin.PostFreezeDelta ? Guid.Empty : Guid.NewGuid(), Hash(fact));
    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        public Database Db { get; private set; } = null!;
        public Execution Execution { get; } = new();
        public Store Store { get; private set; } = null!;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Company2 { get; } = Guid.NewGuid();
        public Guid Generation { get; } = Guid.NewGuid();
        public ProjectionDatasetBinding Binding { get; private set; } = null!;
        public ProjectionFactDataset Dataset => new(Binding, InventoryCommonExpectedProjectionBuilder.Sources, 10);
        public ScopeReferenceChangedV1 CompanyFact { get; private set; } = null!;
        public ScopeReferenceChangedV1 Site { get; private set; } = null!;
        public PartChangedV1 Part { get; private set; } = null!;
        public PartChangedV1 Part2 { get; private set; } = null!;
        public Facts Reader(bool filtered = false) => new(
            filtered ? [Frozen(CompanyFact, "Scope", 0), Frozen(Site, "Scope", 1),
                Frozen(Site with { Id = Guid.NewGuid(), CompanyId = Guid.Empty, Kind = "Tenant" }, "Scope", 2),
                Frozen(Site with { Id = Guid.NewGuid(), CompanyId = Guid.Empty, Kind = "Currency" }, "Scope", 3)] :
                [Frozen(CompanyFact, "Scope", 0), Frozen(Site, "Scope", 1)],
            [Frozen(Part, "Part", 0), Frozen(Part2, "Part", 1)]);
        public async Task Initialize()
        {
            await connection.OpenAsync();
            Db = new(new DbContextOptionsBuilder<Database>().UseSqlite(connection).Options); await Db.Database.EnsureCreatedAsync();
            Store = new(Db, Execution);
            Binding = new(Guid.NewGuid(), Guid.NewGuid(), Tenant, Generation, Hash("closed source manifest"), 20, "Inventory.Common", Hash("closed consumer manifest"), 1);
            CompanyFact = new() { EventId = Guid.NewGuid(), TenantId = Tenant, CompanyId = Company, Id = Company, Kind = "Company", Code = "CO", Name = "Company", Version = 4, IsActive = true, Timestamp = Stamp, TimeZoneId = "UTC" };
            Site = CompanyFact with { EventId = Guid.NewGuid(), Id = Guid.NewGuid(), Kind = "Site", Code = "SITE", Name = "Site", IsDeleted = true, IsActive = false };
            Part = new() { EventId = Guid.NewGuid(), TenantId = Tenant, CompanyId = Company, Id = Guid.NewGuid(), Version = 4, BaseUomId = Guid.NewGuid(), PartNumber = "PART", Name = "Not stored name", SetupStatus = "Ready", ItemType = "Stock", ProductType = "Manufactured", LifecycleStatus = "Active", RevisionControl = "None", SerialTracking = "None", LotTracking = "None", IsActive = true, Timestamp = Stamp };
            Part2 = Part with { EventId = Guid.NewGuid(), CompanyId = Company2, PartNumber = "OTHER-COMPANY" };
            await Apply(CompanyFact); await Apply(Site); await Apply(Part); await Apply(Part2); Readonly();
        }
        public void Readonly() => Execution.Current = new("Inventory.Common", Tenant, Guid.Empty, Generation,
            ProjectionExecutionKind.DerivedExportReconciliation, Binding.OperationId, Binding.ClaimNumber, true);
        public async Task Apply<T>(T fact, ProjectionImportKind? importKind = null) where T : class, IIntegrationEvent
        {
            var company = fact is ScopeReferenceChangedV1 scope ? scope.CompanyId : ((PartChangedV1)(object)fact).CompanyId;
            var publisher = fact is ScopeReferenceChangedV1 ? "Finance.Common" : "Inventory.Items";
            var import = importKind is null ? null : new ProjectionImportProvenance(Guid.NewGuid(), publisher, 0,
                fact.EventId, typeof(T).FullName!, Hash(fact), importKind.Value);
            Execution.Current = new("Inventory.Common", Tenant, company, Generation, ProjectionExecutionKind.StandbyReplay, Binding.OperationId, 1, false, import);
            if (fact is ScopeReferenceChangedV1 s) await new InventoryScopeReferenceHandler(Store, Execution).HandleAsync(s);
            else await new InventoryPartReferenceHandler(Store, Execution).HandleAsync((PartChangedV1)(object)fact);
        }
        public Task<CanonicalProjectionEvidence> Expected(Facts? reader = null, CancellationToken ct = default) =>
            new InventoryCommonExpectedProjectionBuilder(reader ?? Reader()).BuildAsync(Dataset, ct);
        public Task<CanonicalProjectionEvidence> Actual(CancellationToken ct = default) =>
            new InventoryCommonActualProjectionReader(Store, Execution).ReadAsync(Binding, ct);
        public async ValueTask DisposeAsync() { await Db.DisposeAsync(); await connection.DisposeAsync(); }
    }

    [Fact]
    public async Task RealOwnedProjectionRowsMatchIndependentFilteredPublisherMapping()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var expected = await fixture.Expected(fixture.Reader(true)); var actual = await fixture.Actual();
        Assert.Equal(4, expected.RowCount); Assert.NotEqual(6, expected.RowCount);
        Assert.Equal(expected, actual);
        Assert.Equal(fixture.Part.Id, fixture.Part2.Id); // Same source ID in another company is another semantic key.
        var old = new InventoryScopeReference { Id = fixture.Site.Id, TenantId = fixture.Tenant, CompanyId = fixture.Company,
            GenerationId = ProjectionGenerations.Legacy, Kind = "Site", Code = "WRONG OLD BODY", Version = 999, ModifiedAt = Stamp };
        fixture.Db.Add(old); await fixture.Db.SaveChangesAsync();
        Assert.Equal(expected, await fixture.Expected()); Assert.Equal(actual, await fixture.Actual());
        var originalHeader = fixture.Site.EventId;
        await foreach (var entry in fixture.Reader().ReadAsync<ScopeReferenceChangedV1>(fixture.Dataset))
            if (entry.Fact.Id == fixture.Site.Id)
            {
                Assert.Equal(originalHeader, entry.Fact.EventId);
                Assert.Equal(Stamp, entry.Fact.Timestamp);
                Assert.Equal(Hash(fixture.Site), entry.PayloadDigest);
            }
    }

    [Theory]
    [InlineData("Code")][InlineData("Name")][InlineData("Version")][InlineData("Tombstone")]
    [InlineData("Drop")][InlineData("Extra")][InlineData("Facet")][InlineData("TimeZone")]
    [InlineData("SourceTimestamp")][InlineData("PartNumber")][InlineData("BaseUom")][InlineData("SetupStatus")][InlineData("IsActive")]
    public async Task CorruptShadowSemanticFieldsAreDetectedWithoutChangingExpected(string corruption)
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var expected = await fixture.Expected();
        var site = await fixture.Db.Set<InventoryScopeReference>().SingleAsync(x => x.Id == fixture.Site.Id);
        var part = await fixture.Db.Set<InventoryPartReference>().SingleAsync(x => x.CompanyId == fixture.Company);
        switch (corruption)
        {
            case "Code": site.Code = "CORRUPT"; break;
            case "Name": site.Name = "CORRUPT"; break;
            case "Version": site.Version++; break;
            case "Tombstone": site.IsDeleted = !site.IsDeleted; break;
            case "Drop": fixture.Db.Remove(site); break;
            case "Extra": fixture.Db.Add(new InventoryScopeReference { Id = Guid.NewGuid(), TenantId = fixture.Tenant, CompanyId = fixture.Company, GenerationId = fixture.Generation, Kind = "Site", Code = "EXTRA", Name = "Extra", ModifiedAt = Stamp }); break;
            case "Facet": (await fixture.Db.Set<InventoryScopeReference>().SingleAsync(x => x.Id == fixture.CompanyFact.Id)).Kind = "Site"; break;
            case "TimeZone": site.TimeZoneId = "CORRUPT"; break;
            case "SourceTimestamp": site.ModifiedAt = Stamp.AddSeconds(1); break;
            case "PartNumber": part.PartNumber = "CORRUPT"; break;
            case "BaseUom": part.BaseUomId = Guid.NewGuid(); break;
            case "SetupStatus": part.SetupStatus = "CORRUPT"; break;
            case "IsActive": part.IsActive = false; break;
        }
        await fixture.Db.SaveChangesAsync();
        Assert.Equal(expected, await fixture.Expected());
        Assert.NotEqual(expected.Digest, (await fixture.Actual()).Digest);
    }

    [Fact]
    public async Task BookkeepingIsExcludedButOriginalPublisherAuditHeaderIsRetained()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var before = await fixture.Actual(); var expected = await fixture.Expected();
        var eventId = fixture.Site.EventId; var timestamp = fixture.Site.Timestamp;
        foreach (var row in await fixture.Db.Set<InventoryScopeReference>().ToListAsync())
        { row.ObservedAt = Stamp.AddYears(1); row.CreatedAt = Stamp.AddYears(2); row.CreatedBy = Guid.NewGuid(); row.ModifiedBy = Guid.NewGuid(); }
        await fixture.Db.SaveChangesAsync();
        Assert.Equal(before, await fixture.Actual()); Assert.Equal(expected, await fixture.Expected());
        Assert.Equal(eventId, fixture.Site.EventId); Assert.Equal(timestamp, fixture.Site.Timestamp);
    }

    [Fact]
    public async Task HigherVersionsAndSealedDerivedEqualCorrectionHaveExplicitPrecedence()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var derived = fixture.Site with { Code = "DERIVED", Name = "Derived canonical site" };
        var delta = derived with { EventId = Guid.NewGuid(), Version = 5, Code = "DELTA", Timestamp = Stamp.AddMinutes(1) };
        var facts = new Facts([Frozen(fixture.CompanyFact, "Scope", 0), Frozen(fixture.Site, "Scope", 1),
            Frozen(derived, "Scope", 0, ProjectionFactOrigin.DerivedFrozen), Frozen(delta, "Scope", 11, ProjectionFactOrigin.PostFreezeDelta),
            Frozen(fixture.Site with { EventId = Guid.NewGuid(), Version = 3 }, "Scope", 12, ProjectionFactOrigin.PostFreezeDelta)],
            [Frozen(fixture.Part, "Part", 0), Frozen(fixture.Part2, "Part", 1)]);
        await fixture.Apply(derived, ProjectionImportKind.DerivedReconciliation); await fixture.Apply(delta); fixture.Readonly();
        Assert.Equal(await fixture.Expected(facts), await fixture.Actual());
        var sameVersionConflict = new Facts([Frozen(fixture.Site, "Scope", 0),
            Frozen(derived, "Scope", 11, ProjectionFactOrigin.PostFreezeDelta)], []);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Expected(sameVersionConflict));
        var sameSealConflict = new Facts([Frozen(fixture.Site, "Scope", 0), Frozen(derived, "Scope", 1)], []);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Expected(sameSealConflict));
    }

    [Fact]
    public async Task InvalidIdentityProvenanceBoundsAndFacetMovesFailClosed()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        foreach (var invalid in new[]
        {
            Frozen(fixture.Site with { TenantId = Guid.NewGuid() }, "Scope", 0),
            Frozen(fixture.Site with { Version = 0 }, "Scope", 0),
            Frozen(fixture.Site with { EventId = Guid.Empty }, "Scope", 0),
            Frozen(fixture.Site with { Timestamp = default }, "Scope", 0),
            Frozen(fixture.Site, "Scope", 0) with { SealId = Guid.Empty },
            Frozen(fixture.Site, "Scope", 0) with { PayloadDigest = Hash("tampered") },
            Frozen(fixture.Site, "WrongAlias", 0),
            Frozen(fixture.Site, "Scope", 10, ProjectionFactOrigin.PostFreezeDelta),
            Frozen(fixture.Site, "Scope", 21, ProjectionFactOrigin.PostFreezeDelta)
        }) await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Expected(new Facts([invalid], [])));
        var move = fixture.CompanyFact with { Kind = "Site" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Expected(new Facts(
            [Frozen(fixture.CompanyFact, "Scope", 0), Frozen(move, "Scope", 1)], [])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new InventoryCommonExpectedProjectionBuilder(fixture.Reader()).BuildAsync(fixture.Dataset with { BatchSize = 101 }));
    }

    [Fact]
    public async Task ActualReaderRequiresExactTrustedReadonlyFixedGenerationScope()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var valid = fixture.Execution.Current!;
        foreach (var invalid in new[] { valid with { AllCompanies = false }, valid with { GenerationId = ProjectionGenerations.Legacy },
            valid with { ClaimNumber = 2 }, valid with { OperationId = Guid.NewGuid() }, valid with { CompanyId = fixture.Company },
            valid with { Kind = ProjectionExecutionKind.StandbyReplay }, valid with { Kind = ProjectionExecutionKind.FrozenExport } })
        { fixture.Execution.Current = invalid; await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Actual()); }
        fixture.Execution.Current = null; await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Actual());
    }

    [Fact]
    public async Task KeysetPagesBeyondOneHundredAndCancellationRemainBounded()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        for (var i = 0; i < 105; i++) await fixture.Apply(fixture.Part with { EventId = Guid.NewGuid(), Id = Guid.NewGuid(), PartNumber = "PART-" + i });
        fixture.Readonly(); Assert.Equal(109, (await fixture.Actual()).RowCount);
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Expected(ct: cancel.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Actual(cancel.Token));
    }

    [Fact]
    public void RegistrationDoesNotManufactureProgressOrGenerationVerifier()
    {
        var services = new ServiceCollection().AddInventoryCommonSetup();
        Assert.Contains(services, x => x.ServiceType == typeof(IOwnerExpectedProjectionBuilder));
        Assert.Contains(services, x => x.ServiceType == typeof(IOwnerActualProjectionReader));
        Assert.DoesNotContain(services, x => x.ServiceType == typeof(IProjectionGenerationVerifier) || x.ServiceType == typeof(IProjectionProgressEvidenceReader));
        Assert.Equal(ProjectionCanonicalEvidence.StableJson(new { B = 2, A = 1 }), ProjectionCanonicalEvidence.StableJson(new { A = 1, B = 2 }));
    }
}
