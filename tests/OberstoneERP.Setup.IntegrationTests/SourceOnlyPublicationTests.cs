extern alias erp;
using Root = erp::OberstoneERP.Infrastructure.Setup;
using RootDb = erp::OberstoneERP.OberstoneDbContext;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Genuine full-twelve ROOT fence + real Finance publisher Tenant/Currency/Company/Site export.
/// Prepares Finance source-only policy ONLY; eleven missing consumer proofs correctly prohibit publication.</summary>
public sealed class SourceOnlyPublicationTests
{
    private static readonly DateTime Stamp = new(2025, 6, 7, 8, 9, 10, DateTimeKind.Utc);
    public sealed class SourceDb(DbContextOptions<RootDb> options) : RootDb(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            Root.ProjectionEpochModel.AddProjectionEpochRuntimeEntities(model); Root.FrozenExportModel.AddFrozenExportEntities(model);
            ProjectionFenceDrainModel.AddProjectionFenceDrainEntities(model); SourceOnlyPublicationModel.AddSourceOnlyPublicationEntities(model);
            Root.ProjectionRebuildRegistration.AddProjectionRebuildModel(model); Root.ProjectionRebuildBridgeModel.AddProjectionRebuildBridgeEntities(model);
            model.ApplyErpMessagingSchema();
            model.Entity<Tenant>().Ignore(x => x.Companies).Ignore(x => x.Sites).Ignore(x => x.Currencies).HasKey(x => x.Id);
            model.Entity<Currency>().Ignore(x => x.Tenant).Ignore(x => x.ExchangeRatesFrom).Ignore(x => x.ExchangeRatesTo).HasKey(x => x.Id);
            model.Entity<Company>().Ignore(x => x.Tenant).Ignore(x => x.DefaultCurrency).Ignore(x => x.Sites).HasKey(x => x.Id);
            model.Entity<Site>().Ignore(x => x.Tenant).Ignore(x => x.Company).HasKey(x => x.Id);
            model.Entity<Tenant>().Property(x => x.Version).IsConcurrencyToken(); model.Entity<Currency>().Property(x => x.Version).IsConcurrencyToken();
            model.Entity<Company>().Property(x => x.Version).IsConcurrencyToken(); model.Entity<Site>().Property(x => x.Version).IsConcurrencyToken();
        }
    }
    private sealed class ExpiringLeaseGuard : Root.IProjectionRebuildLeaseGuard
    {
        private readonly Root.ProjectionRebuildWorkerLeaseGuard actual = new(); private int calls;
        public async Task AssertAsync(DbContext db, Root.ProjectionRebuildWorkerLease lease, CancellationToken ct = default)
        {
            await actual.AssertAsync(db, lease, ct);
            if (++calls == 2)
                await db.Set<Root.ProjectionRebuildOperation>().Where(x => x.Id == lease.OperationId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseUntilUtcTicks, DateTime.UtcNow.AddSeconds(-1).Ticks), ct);
            // Fault injection updates only test lease metadata INSIDE the transaction. The real guard must
            // reject the actual expired row before commit and roll back ALL attempted effects.
        }
    }
    private sealed class Fixture(SqliteConnection anchor, ServiceProvider services) : IAsyncDisposable
    {
        public ServiceProvider Services { get; } = services;
        public Guid TenantId { get; } = Guid.NewGuid();
        public Guid OperationId { get; } = Guid.NewGuid();
        public Guid GenerationId { get; } = Guid.NewGuid();
        public Guid ExportId { get; } = Guid.NewGuid();
        public ProjectionSourceOnlyPublicationCoordinator Policy => new(Services.GetRequiredService<IServiceScopeFactory>());
        public static async Task<Fixture> Create(bool initialDrain = true, bool sources = true, bool invalidRoles = false, bool expireAtCommit = false)
        {
            var anchor = new SqliteConnection($"Data Source=source-policy-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False;Default Timeout=1");
            await anchor.OpenAsync();
            var services = new ServiceCollection().AddLogging();
            services.AddScoped<SourceDb>(_ => new(new DbContextOptionsBuilder<RootDb>().UseSqlite(anchor.ConnectionString).Options));
            services.AddScoped<RootDb>(sp => sp.GetRequiredService<SourceDb>()); services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddScoped(typeof(IModuleStore<>), typeof(Root.ModuleStore<>)); Root.SetupComposition.AddSetupModules(services);
            if (invalidRoles) services.AddSingleton(new ProjectionHandlerRegistration(typeof(InventoryScopeReferenceHandler), typeof(ScopeReferenceChangedV1), "Finance.Common", RebuildHandlerRole.Projection));
            services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<SourceDb>());
            Root.Ef10MessagingStorageRegistration.AddEf10MessagingStorage<SourceDb>(services); Root.ProjectionRuntimeRegistration.AddProjectionEpochInfrastructure(services);
            if (expireAtCommit) services.AddSingleton<Root.IProjectionRebuildLeaseGuard>(new ExpiringLeaseGuard());
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var fixture = new Fixture(anchor, provider);
            try
            {
                await using (var scope = provider.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<SourceDb>(); await db.Database.EnsureCreatedAsync();
                    if (sources)
                    {
                        var currency = new Currency { Id = Guid.NewGuid(), TenantId = fixture.TenantId, Version = 11, Code = "USD", Name = "Dollar", IsDeleted = true, IsActive = false, CreatedAt = Stamp, Symbol = "$", DecimalPlaces = 2 };
                        var company = new Company { Id = Guid.NewGuid(), TenantId = fixture.TenantId, Version = 12, Code = "COMPANY", Name = "Company", DefaultCurrencyId = currency.Id, CreatedAt = Stamp };
                        db.AddRange(new Tenant { Id = fixture.TenantId, Version = 10, Code = "TENANT", Name = "Tenant", CreatedAt = Stamp, TimeZoneId = "UTC", Locale = "en-US" }, currency, company,
                            new Site { Id = Guid.NewGuid(), TenantId = fixture.TenantId, CompanyId = company.Id, Version = 13, Code = "SITE", Name = "Site", CreatedAt = Stamp, IsDeleted = true, IsActive = false, TimeZoneId = "UTC" });
                        await db.SaveChangesAsync();
                    }
                    var runtime = scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>();
                    var participants = ProjectionFenceDrainCoordinator.RequiredParticipants(scope.ServiceProvider);
                    await runtime.BeginAsync(fixture.OperationId, fixture.TenantId, fixture.GenerationId, participants.ToArray());
                    foreach (var owner in Root.SetupComposition.Owners) await runtime.PrepareStandbyAsync(fixture.OperationId, owner, 1);
                }
                if (initialDrain) await new ProjectionFenceDrainCoordinator(provider.GetRequiredService<IServiceScopeFactory>()).FenceAllAndDrainAsync(fixture.OperationId, 1);
                await using (var scope = provider.CreateAsyncScope())
                    await scope.ServiceProvider.GetRequiredService<Root.FrozenExportCoordinator>().FreezeAsync(new(fixture.OperationId, fixture.ExportId, fixture.TenantId, "Finance.Common", fixture.GenerationId, 1, 2));
                return fixture;
            }
            catch { await fixture.DisposeAsync(); throw; }
        }
        public async Task<Root.ProjectionRebuildWorkerLease> EnrollAndMint()
        {
            await using var scope = Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var db = sp.GetRequiredService<SourceDb>();
            var participants = ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray();
            var source = sp.GetServices<IFrozenReferenceExporter>().Concat(sp.GetServices<IFrozenDerivedReferenceExporter>())
                .SelectMany(x => x.ContractTypes.Select(t => new { x.Owner, ContractName = t.FullName, AssemblyName = t.Assembly.GetName().Name }))
                .Distinct().OrderBy(x => x.Owner, StringComparer.Ordinal).ThenBy(x => x.ContractName, StringComparer.Ordinal).ToArray();
            var sourceHash = RebuildProofs.Digest(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(source));
            var consumerHash = RebuildProofs.Digest(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(participants.Where(x => !x.SourceOnly)));
            var planHash = RebuildProofs.Digest(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { Source = sourceHash, Consumer = consumerHash, Participants = participants }));
            var worker = Guid.NewGuid();
            var operation = new Root.ProjectionRebuildOperation { Id = OperationId, Generation = GenerationId, TenantId = TenantId,
                Mode = RebuildMode.TenantGlobalCatalog, State = "Running", ClaimNumber = 1, LeaseOwner = worker,
                LeaseUntilUtcTicks = DateTime.UtcNow.AddMinutes(5).Ticks, CreatedUtcTicks = DateTime.UtcNow.Ticks, UpdatedUtcTicks = DateTime.UtcNow.Ticks };
            db.Add(operation); db.Add(Root.ProjectionRebuildBridgeState.Enroll(operation, ProjectionGenerations.Legacy, participants, sourceHash, consumerHash, planHash));
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            // Execute the REAL internal ROOT mint (not a reflected capability constructor or clone).
            var mint = typeof(Root.ProjectionRebuildWorkerLeaseGuard).GetMethod("MintAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var lease = await (Task<Root.ProjectionRebuildWorkerLease>)mint.Invoke(new Root.ProjectionRebuildWorkerLeaseGuard(), [db, OperationId, worker, 1L, CancellationToken.None])!;
            await tx.CommitAsync(); return lease;
        }
        public async Task Claim(long claim, string? onlyOwner = null)
        {
            await using var scope = Services.CreateAsyncScope(); var runtime = scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>();
            foreach (var owner in onlyOwner is null ? Root.SetupComposition.Owners : new[] { onlyOwner }) await runtime.PrepareStandbyAsync(OperationId, owner, claim);
        }
        public async Task AppendUnrelated(int count)
        {
            await using var scope = Services.CreateAsyncScope(); var events = scope.ServiceProvider.GetRequiredService<IEventStoreStorage>();
            for (var i = 0; i < count; i++) await events.AppendEventAsync(new EventEnvelope { EventId = Guid.NewGuid(), EventName = "Unrelated", EventVersion = 1, TypeName = "Unrelated.Contract", Payload = [1], Timestamp = DateTimeOffset.UtcNow });
        }
        public async Task Pending(bool leased)
        {
            await using var scope = Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
            var message = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = TenantId, Id = TenantId, CompanyId = Guid.Empty, Version = 10, Kind = "Tenant", Code = "TENANT", Name = "Tenant", IsActive = true, Timestamp = new DateTimeOffset(Stamp) };
            await using var tx = await db.Database.BeginTransactionAsync(); await scope.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(message, new EfTransactionContext(tx)); await tx.CommitAsync();
            if (leased) Assert.Single(await scope.ServiceProvider.GetRequiredService<IOutboxStorage>().GetUnpublishedMessagesAsync(1, "relay-inflight", TimeSpan.FromMinutes(2)));
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); await anchor.DisposeAsync(); }
    }

    [Fact]
    public async Task RealFourSourceFactsJustifyEmptyConsumerPolicyWithoutPretendingSourcesAreEmpty()
    {
        await using var f = await Fixture.Create();
        var proof = await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0);
        Assert.Equal(4, proof.SourceFactCount); Assert.Equal(0, proof.ExpectedProjectionRows); Assert.Equal(0, proof.ActualProjectionRows);
        Assert.NotEqual(RebuildProofs.Digest([]), proof.EmptyProjectionPolicyDigest);
        await using var scope = f.Services.CreateAsyncScope(); var sp = scope.ServiceProvider; var db = sp.GetRequiredService<SourceDb>();
        Assert.DoesNotContain(sp.GetServices<ProjectionHandlerRegistration>(), x => x.Owner == "Finance.Common");
        var finance = await db.Set<Root.ProjectionModuleEpoch>().SingleAsync(x => x.Owner == "Finance.Common");
        Assert.True(finance.Prepared); Assert.True(finance.Fenced); Assert.Equal(proof.CoveredThrough, finance.PreparedThrough); Assert.Equal(proof.EmptyProjectionPolicyDigest, finance.PreparedDigest);
        Assert.All(await db.Set<Root.ProjectionModuleEpoch>().Where(x => x.Owner != "Finance.Common").AsNoTracking().ToArrayAsync(), x => { Assert.False(x.Prepared); Assert.True(x.Fenced); });
        var frozen = sp.GetRequiredService<Root.FrozenExportCoordinator>(); var state = await db.Set<Root.FrozenExportState>().SingleAsync();
        var kinds = new List<string>();
        for (long i = 0; i < state.ChunkCount; i++)
        {
            var chunk = await frozen.ReadChunkAsync(f.ExportId, f.TenantId, "Finance.Common", i);
            foreach (var fact in chunk.Facts)
            {
                var serializer = sp.GetRequiredService<IEventSerializer>();
                kinds.Add(fact.ContractName == typeof(BootstrapReferenceChangedV1).FullName ? serializer.DeserializePayload<BootstrapReferenceChangedV1>(fact.Payload).Kind : serializer.DeserializePayload<ScopeReferenceChangedV1>(fact.Payload).Kind);
            }
        }
        Assert.Equal(new[] { "Company", "Currency", "Site", "Tenant" }, kinds.OrderBy(x => x));
        Assert.Equal(10, (await db.Set<Tenant>().SingleAsync()).Version); Assert.Equal(11, (await db.Set<Currency>().SingleAsync()).Version);
        Assert.Equal(12, (await db.Set<Company>().SingleAsync()).Version); Assert.Equal(13, (await db.Set<Site>().SingleAsync()).Version);
        Assert.Empty(await db.Set<OutboxMessage>().ToListAsync()); Assert.Empty(await db.Set<ConsumerOffset>().ToListAsync()); Assert.Empty(await db.Set<Root.ProjectionGenerationReceipt>().ToListAsync());
        var runtime = sp.GetRequiredService<Root.ProjectionEpochRuntime>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.PublishTenantEpochAsync(f.OperationId, 0));
        Assert.Equal(ProjectionGenerations.Legacy, await runtime.CurrentGenerationAsync(f.TenantId)); Assert.False((await db.Set<Root.ProjectionEpochOperation>().AsNoTracking().SingleAsync()).Published);
    }

    [Fact]
    public async Task ActualSourcePublicationCoverageMayAdvanceWithoutFabricatingConsumerCursor()
    {
        await using var f = await Fixture.Create(); await f.AppendUnrelated(77);
        var proof = await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 77);
        Assert.Equal(77, proof.CoveredThrough); Assert.Equal(0, proof.CapturedSourceHead); Assert.Equal(4, proof.SourceFactCount);
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
        var original = await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(db, scope.ServiceProvider, f.OperationId, 1);
        Assert.Equal(0, original.LogHead); Assert.Equal(proof.InitialDrainProofDigest, original.BindingDigest);
        var finance = await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.Owner == "Finance.Common"); Assert.Equal(77, finance.DrainedThrough); Assert.Equal(77, finance.PreparedThrough);
        Assert.Equal(77, await db.Set<EventLog>().CountAsync()); Assert.Empty(await db.Set<Root.ProjectionGenerationReceipt>().ToListAsync());
    }

    [Fact]
    public async Task EmptySourceExportStillRequiresRealPublisherAndZeroRolePolicyAuthentication()
    {
        await using var f = await Fixture.Create(sources: false);
        var proof = await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0);
        Assert.Equal(0, proof.SourceFactCount); Assert.Equal(0, proof.ActualProjectionRows);
        Assert.True(RebuildProofs.IsDigest(proof.SourceManifestDigest)); Assert.True(RebuildProofs.IsDigest(proof.ExportBindingDigest));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task ActualCommittedOrLeasedOutboxBlocksSourceOnlyPreparedMetadata(bool leased)
    {
        await using var f = await Fixture.Create(); await f.Pending(leased);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0));
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.False((await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.Owner == "Finance.Common")).Prepared);
        Assert.Empty(await db.Set<SourceOnlyPublicationEvidence>().ToListAsync()); Assert.Single(await db.Set<OutboxMessage>().ToListAsync());
    }

    [Theory]
    [InlineData("owner")][InlineData("generation")][InlineData("claim")][InlineData("head")][InlineData("kind")]
    [InlineData("unsealed")][InlineData("header")][InlineData("fact")][InlineData("chunk")][InlineData("publisher")][InlineData("zero")]
    public async Task AlteredBorrowedSealHeaderKindBodyAndClaimFailClosed(string corruption)
    {
        await using var f = await Fixture.Create();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SourceDb>(); var export = await db.Set<Root.FrozenExportState>().SingleAsync();
            switch (corruption)
            {
                case "owner": export.Owner = "Inventory.Common"; break;
                case "generation": export.GenerationId = Guid.NewGuid(); break;
                case "claim": export.ClaimNumber = 99; break;
                case "head": export.SourceHead = -1; break;
                case "kind": export.Kind = ProjectionImportKind.DerivedReconciliation; break;
                case "unsealed": export.Sealed = false; break;
                case "header": export.BindingDigest = RebuildProofs.Digest([1]); break;
                case "fact": (await db.Set<Root.FrozenExportFact>().FirstAsync()).Payload = [1]; break;
                case "chunk": (await db.Set<Root.FrozenExportChunk>().FirstAsync()).Digest = RebuildProofs.Digest([1]); break;
                case "publisher": (await db.Set<Root.FrozenExportFact>().FirstAsync()).ContractName = typeof(OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1).FullName!; break;
                case "zero":
                    export.FactCount = 0; export.ChunkCount = 0; export.Digest = RebuildProofs.Digest([]);
                    export.BindingDigest = RebuildProofs.Digest(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {
                        export.Id, export.OperationId, export.TenantId, export.Owner, export.GenerationId, export.ClaimNumber,
                        export.SourceHead, export.FactCount, export.ChunkCount, export.Kind, export.Digest }));
                    break; // Even a recomputed empty header must not conceal the FOUR actual durable source facts.
            }
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAnyAsync<Exception>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0));
        await using var read = f.Services.CreateAsyncScope(); var context = read.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.Empty(await context.Set<SourceOnlyPublicationEvidence>().ToListAsync()); Assert.False((await context.Set<Root.ProjectionModuleEpoch>().SingleAsync(x => x.Owner == "Finance.Common")).Prepared);
    }

    [Fact]
    public async Task MissingInitialBarrierOrFutureHeadCannotBeManufacturedAfterExport()
    {
        await using (var missing = await Fixture.Create(initialDrain: false))
        {
            await Assert.ThrowsAnyAsync<Exception>(() => missing.Policy.PrepareAsync(missing.OperationId, 1, missing.ExportId, 0));
            await using var scope = missing.Services.CreateAsyncScope(); Assert.Empty(await scope.ServiceProvider.GetRequiredService<SourceDb>().Set<ProjectionFenceDrainEvidence>().ToListAsync());
        }
        await using var f = await Fixture.Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 99));
        await using var verify = f.Services.CreateAsyncScope(); var db = verify.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.Empty(await db.Set<SourceOnlyPublicationEvidence>().ToListAsync()); Assert.False((await db.Set<Root.ProjectionModuleEpoch>().SingleAsync(x => x.Owner == "Finance.Common")).Prepared);
    }

    [Fact]
    public async Task RestartClaimTwoReusesImmutablePolicyAndRejectsStaleClaimOrChangedRequiredHead()
    {
        await using var f = await Fixture.Create(); var first = await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0);
        await f.AppendUnrelated(77); await f.Claim(2);
        var second = await f.Policy.PrepareAsync(f.OperationId, 2, f.ExportId, 0);
        Assert.Equal(first.ProofDigest, second.ProofDigest); Assert.Equal(1, second.CreationClaim); Assert.Equal(0, second.CoveredThrough); Assert.Equal(4, second.SourceFactCount);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0));
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 2, f.ExportId, 77));
    }

    [Fact]
    public async Task ReadonlyInitialLoanDoesNotRewriteIndependentPublisherClaimsOrMarkers()
    {
        await using var f = await Fixture.Create(); await f.Claim(2, "Inventory.Common");
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
        var before = await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().OrderBy(x => x.Owner).ToArrayAsync();
        var initial = await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(db, scope.ServiceProvider, f.OperationId, 2);
        var after = await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().OrderBy(x => x.Owner).ToArrayAsync();
        Assert.Equal(1, initial.CreationClaim); Assert.Equal(before.Select(x => (x.Owner, x.GreatestClaim, x.Version, x.GateToken, x.DrainedThrough)), after.Select(x => (x.Owner, x.GreatestClaim, x.Version, x.GateToken, x.DrainedThrough)));
        Assert.Equal(1, after.Single(x => x.Owner == "Finance.Common").GreatestClaim); Assert.Equal(2, after.Single(x => x.Owner == "Inventory.Common").GreatestClaim);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 2, f.ExportId, 0)); // Mutating ALL-owner barrier still requires exact action-worker claims.
    }

    [Theory]
    [InlineData("token")][InlineData("initial")][InlineData("policy")][InlineData("roles")]
    public async Task AlteredFenceDrainPolicyOrDeclaredRoleCannotAuthenticateSourceOnlySuccess(string corruption)
    {
        await using var f = await Fixture.Create(); await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
            if (corruption == "token") (await db.Set<Root.ProjectionModuleEpoch>().SingleAsync(x => x.Owner == "Finance.Common")).GateToken = Guid.NewGuid();
            if (corruption == "initial") (await db.Set<ProjectionFenceDrainEvidence>().SingleAsync()).SourceManifestDigest = RebuildProofs.Digest([1]);
            if (corruption == "policy") (await db.Set<SourceOnlyPublicationEvidence>().SingleAsync()).SourceFactCount = 0;
            if (corruption == "roles")
            {
                var op = await db.Set<Root.ProjectionEpochOperation>().SingleAsync();
                var entries = System.Text.Json.JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson)!;
                var index = Array.FindIndex(entries, x => x.Owner == "Finance.Common"); entries[index] = entries[index] with { SourceOnly = false, ProjectionHandlerCount = 1 };
                op.ParticipantsJson = System.Text.Json.JsonSerializer.Serialize(entries);
            }
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0));
    }

    [Fact]
    public async Task ReadonlySourcePolicyAuthenticationNeverCreatesOrAdvancesMetadata()
    {
        await using var f = await Fixture.Create();
        await using (var missing = f.Services.CreateAsyncScope())
            await Assert.ThrowsAsync<InvalidOperationException>(() => ProjectionSourceOnlyPublicationCoordinator.ReadAuthenticatedEvidenceAsync(
                missing.ServiceProvider.GetRequiredService<SourceDb>(), missing.ServiceProvider, f.OperationId, 1, SourceOnlyPublicationPhase.Prepared, 0));
        var expected = await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0);
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
        var before = await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().OrderBy(x => x.Owner).ToArrayAsync();
        var read = await ProjectionSourceOnlyPublicationCoordinator.ReadAuthenticatedEvidenceAsync(db, scope.ServiceProvider, f.OperationId, 1, SourceOnlyPublicationPhase.Prepared, 0);
        Assert.Equal(expected.ProofDigest, read.ProofDigest);
        var after = await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().OrderBy(x => x.Owner).ToArrayAsync();
        Assert.Equal(before.Select(x => (x.Version, x.GreatestClaim, x.DrainedThrough, x.PreparedThrough, x.GateToken)), after.Select(x => (x.Version, x.GreatestClaim, x.DrainedThrough, x.PreparedThrough, x.GateToken)));
        Assert.Single(await db.Set<SourceOnlyPublicationEvidence>().ToListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => ProjectionSourceOnlyPublicationCoordinator.ReadAuthenticatedEvidenceAsync(db, scope.ServiceProvider, f.OperationId, 1, SourceOnlyPublicationPhase.Prepared, 1));
    }

    [Theory]
    [InlineData("missing")][InlineData("expired")][InlineData("stale")]
    public async Task EnrolledSourceOnlyTransactionsRequireGenuineLiveWorkerLeaseAndProduceZeroEffects(string fault)
    {
        await using var f = await Fixture.Create(); var lease = await f.EnrollAndMint();
        await using (var alter = f.Services.CreateAsyncScope())
        {
            var db = alter.ServiceProvider.GetRequiredService<SourceDb>();
            if (fault == "expired") await db.Set<Root.ProjectionRebuildOperation>().Where(x => x.Id == f.OperationId).ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseUntilUtcTicks, DateTime.UtcNow.AddSeconds(-1).Ticks));
            if (fault == "stale") await db.Set<Root.ProjectionRebuildOperation>().Where(x => x.Id == f.OperationId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ClaimNumber, 2));
        }
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0, default, fault == "missing" ? null : lease));
        Assert.StartsWith("RebuildWorkerLease", error.Message);
        await using var read = f.Services.CreateAsyncScope(); var context = read.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.Empty(await context.Set<SourceOnlyPublicationEvidence>().ToListAsync());
        Assert.All(await context.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.False(x.Prepared));
        Assert.Equal(11, (await context.Set<Currency>().SingleAsync()).Version); Assert.Empty(await context.Set<ConsumerOffset>().ToListAsync());
    }

    [Theory]
    [InlineData("missing")][InlineData("expired")][InlineData("stale")]
    public async Task EnrolledFenceOwnTransactionsRequireLiveCapabilityBeforeAnyGateEffect(string fault)
    {
        await using var f = await Fixture.Create(initialDrain: false); var lease = await f.EnrollAndMint();
        await using (var alter = f.Services.CreateAsyncScope())
        {
            var db = alter.ServiceProvider.GetRequiredService<SourceDb>();
            if (fault == "expired") await db.Set<Root.ProjectionRebuildOperation>().Where(x => x.Id == f.OperationId).ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseUntilUtcTicks, DateTime.UtcNow.AddSeconds(-1).Ticks));
            if (fault == "stale") await db.Set<Root.ProjectionRebuildOperation>().Where(x => x.Id == f.OperationId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ClaimNumber, 2));
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ProjectionFenceDrainCoordinator(f.Services.GetRequiredService<IServiceScopeFactory>())
            .FenceAllAndDrainAsync(f.OperationId, 1, default, fault == "missing" ? null : lease));
        await using var read = f.Services.CreateAsyncScope(); var context = read.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.Empty(await context.Set<ProjectionFenceDrainEvidence>().ToListAsync());
        Assert.All(await context.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => { Assert.False(x.Fenced); Assert.Equal(-1, x.DrainedThrough); });
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task ActualExpiryBeforeOwnedCommitRollsBackAttemptedRootEffects(bool sourceOnly)
    {
        await using var f = await Fixture.Create(initialDrain: sourceOnly, expireAtCommit: true); var lease = await f.EnrollAndMint();
        var failure = sourceOnly
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0, default, lease))
            : await Assert.ThrowsAsync<InvalidOperationException>(() => new ProjectionFenceDrainCoordinator(f.Services.GetRequiredService<IServiceScopeFactory>()).FenceAllAndDrainAsync(f.OperationId, 1, default, lease));
        Assert.Equal("RebuildWorkerLeaseExpired", failure.Message);
        await using var read = f.Services.CreateAsyncScope(); var context = read.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.Empty(await context.Set<SourceOnlyPublicationEvidence>().ToListAsync());
        Assert.All(await context.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.False(x.Prepared));
        if (!sourceOnly) { Assert.Empty(await context.Set<ProjectionFenceDrainEvidence>().ToListAsync()); Assert.All(await context.Set<Root.ProjectionModuleEpoch>().ToArrayAsync(), x => Assert.False(x.Fenced)); }
    }

    [Fact]
    public async Task GenuineLiveCapabilityTraversesAllSourceOnlyNestedOwnedTransactions()
    {
        await using var f = await Fixture.Create(); var lease = await f.EnrollAndMint();
        var proof = await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0, default, lease);
        Assert.Equal(4, proof.SourceFactCount); Assert.Equal(0, proof.ActualProjectionRows);
        await using var read = f.Services.CreateAsyncScope(); var db = read.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.True((await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.Owner == "Finance.Common")).Prepared);
        Assert.False((await db.Set<Root.ProjectionEpochOperation>().AsNoTracking().SingleAsync()).Published);
    }

    [Fact]
    public async Task WrongActualProjectionRegistrationAndUnpublishedFinalPolicyRemainUnsupported()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Fixture.Create(invalidRoles: true));
        await using var f = await Fixture.Create(); await f.Policy.PrepareAsync(f.OperationId, 1, f.ExportId, 0);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Policy.VerifyFinalAsync(f.OperationId, 1, f.ExportId, 0));
        await using var scope = f.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<SourceDb>();
        Assert.Single(await db.Set<SourceOnlyPublicationEvidence>().ToListAsync()); Assert.All(await db.Set<Root.ProjectionModuleEpoch>().AsNoTracking().ToArrayAsync(), x => Assert.True(x.Fenced));
        Assert.Equal(ProjectionGenerations.Legacy, await scope.ServiceProvider.GetRequiredService<Root.ProjectionEpochRuntime>().CurrentGenerationAsync(f.TenantId));
    }
}
