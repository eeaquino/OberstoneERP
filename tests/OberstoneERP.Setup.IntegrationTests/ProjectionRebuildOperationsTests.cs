using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Infrastructure-only SQLite state-machine tests with FAKE proofs, not real owner/provider acceptance.</summary>
public sealed class ProjectionRebuildOperationsTests
{
    private sealed class InfrastructureContext(DbContextOptions<OberstoneDbContext> options) : OberstoneDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            model.AddProjectionRebuildModel();
            model.Entity<EventLogPosition>().HasKey(x => x.Id);
        }
    }
    private sealed class Actor : IRequestScope
    {
        public Guid TenantId { get; init; } = Guid.NewGuid();
        public Guid CompanyId { get; } = Guid.NewGuid();
        public Guid UserId { get; } = Guid.NewGuid();
        public bool Allowed { get; init; } = true;
        public bool HasPermission(string permission) => Allowed;
    }
    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        public ServiceProvider Services { get; private set; } = null!;
        public Actor Actor { get; } = new();
        public ProjectionRebuildExecutor Executor => new(Services.GetRequiredService<IServiceScopeFactory>());
        public async Task Initialize(params FakeOwner[] hooks)
        {
            await connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddSingleton<IRequestScope>(Actor);
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddScoped<OberstoneDbContext>(_ => new InfrastructureContext(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(connection).Options));
            services.AddScoped<ProjectionRebuildOperations>();
            foreach (var hook in hooks) services.AddScoped<IModuleRebuild>(_ => hook);
            Services = services.BuildServiceProvider();
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Add(new EventLogPosition { Id = 1, LastSequenceNumber = 7 });
            await db.SaveChangesAsync();
        }
        public async Task<ProjectionRebuildStatus> Enqueue(string target = "TenantGlobalCatalog")
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync();
            var result = await scope.ServiceProvider.GetRequiredService<ProjectionRebuildOperations>()
                .EnqueueAsync(new() { Target = target }, new DefaultHttpContext(), default);
            await tx.CommitAsync();
            return result;
        }
        public async Task<ProjectionRebuildStatus> Status(Guid id)
        {
            await using var scope = Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ProjectionRebuildOperations>().StatusAsync(id, default);
        }
        public async ValueTask DisposeAsync()
        {
            await Services.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
    private sealed class FakeOwner(string owner) : IModuleRebuild
    {
        private static readonly string EmptyDigest = RebuildProofs.Digest([]);
        private static readonly Guid OldEpoch = Guid.Parse("00000000-0000-0000-0000-000000000001");
        private static readonly Guid ExportId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        private static readonly Guid Gate = Guid.Parse("00000000-0000-0000-0000-000000000003");
        public RebuildStage? RejectStage { get; init; }
        public bool FalseCapabilities { get; init; }
        public int Calls { get; private set; }
        public RebuildManifest Manifest { get; } = new(owner,
            [new("OberstoneERP.Modules." + owner + ".FakeProjection", "Contract.Reference.V1", "Contract.ReferenceV1, Contracts", RebuildHandlerRole.Projection)]);
        public RebuildCapabilities Capabilities => new(true, true, true, true, !FalseCapabilities, true, true, true, true, true, true);
        // Explicit independently reconstructed identity transform over this fixture's EMPTY source dataset.
        // This is only a fake protocol fixture, not advertised infrastructure or owner acceptance.
        public ExpectedProjectionEvidence ExpectedEvidence(RebuildBinding binding) => new(binding, ExportId,
            Manifest.SourceHash(), binding.CutoverHead == 0 ? binding.InitialHead : binding.CutoverHead,
            Manifest.ProjectionHash(), 0, EmptyDigest);
        public Task<RebuildStepResult> ExecuteAsync(RebuildContext context, CancellationToken cancellationToken)
        {
            Calls++;
            var binding = context.Binding with { OldEpoch = OldEpoch };
            RebuildProof? proof = context.Stage switch
            {
                RebuildStage.Prepare => new PrepareRebuildProof(binding, binding.Generation, binding.Generation),
                RebuildStage.Export => new ExportRebuildProof(binding, ExportId, 0, 0, EmptyDigest, Manifest.SourceHash()),
                RebuildStage.Replay => new ReplayRebuildProof(binding, ExportId, 0, binding.InitialHead, 0, EmptyDigest, binding.Generation, binding.Generation, context.ExpectedProjectionEvidence),
                RebuildStage.Verify => new VerifyRebuildProof(binding, 0, EmptyDigest, EmptyDigest, binding.InitialHead),
                RebuildStage.Fence => new FenceRebuildProof(binding, Gate, 0, 0),
                RebuildStage.Drain => new DrainRebuildProof(binding, Gate, 0, 0, binding.InitialHead),
                RebuildStage.Deltas => new DeltaRebuildProof(binding, Gate, binding.CutoverHead, 0, 0, EmptyDigest, EmptyDigest, context.ExpectedProjectionEvidence),
                RebuildStage.Cutover => new PreparedCutoverRebuildProof(binding, Gate, binding.OldEpoch, binding.NewEpoch, binding.CutoverHead),
                RebuildStage.CatchUp => new CatchUpRebuildProof(binding, Gate, binding.NewEpoch, binding.FinalHead, binding.FinalHead, 0),
                RebuildStage.Release => new ReleaseRebuildProof(binding, Gate, binding.NewEpoch, binding.FinalHead, 1, 0),
                _ => null
            };
            if (context.Stage == RejectStage)
                proof = proof switch
                {
                    DrainRebuildProof p => p with { PendingOutboxCount = 1 },
                    CatchUpRebuildProof p => p with { PendingDeliveryCount = 1 },
                    ReleaseRebuildProof p => p with { RemainingGateCount = 1 },
                    _ => null
                };
            return Task.FromResult(new RebuildStepResult(context.Cursor, true, proof));
        }
    }

    [Fact]
    public async Task MissingHooksHonestlyWaitAndNeverManufactureSuccess()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var enqueued = await fixture.Enqueue();
        Assert.True(await fixture.Executor.ExecuteOneAsync(enqueued.Id, default));
        var status = await fixture.Status(enqueued.Id);
        Assert.Equal("WaitingOwners", status.State);
        Assert.Equal("MissingOwnerCapability", status.SafeErrorCode);
        Assert.Equal(SetupComposition.Owners.Length, status.Owners.Count);
        Assert.All(status.Owners, x => { Assert.Equal("OwnerHookNotRegistered", x.SafeMissingCapability); Assert.Empty(x.EvidenceDigests); });
    }

    [Fact]
    public async Task FalseCapabilitiesBlockAllOwnerMutations()
    {
        var hooks = SetupComposition.Owners.Select(x => new FakeOwner(x) { FalseCapabilities = true }).ToArray();
        await using var fixture = new Fixture(); await fixture.Initialize(hooks);
        var operation = await fixture.Enqueue(); await fixture.Executor.ExecuteOneAsync(operation.Id, default);
        var status = await fixture.Status(operation.Id);
        Assert.Equal("WaitingOwners", status.State);
        Assert.All(status.Owners, x => Assert.Equal("GenerationReceipts", x.SafeMissingCapability));
        Assert.All(hooks, x => Assert.Equal(0, x.Calls));
    }

    [Fact]
    public async Task FakeOwnerStateMachineRequiresEveryStageProofBeforeSuccess()
    {
        var hooks = SetupComposition.Owners.Select(x => new FakeOwner(x)).ToArray();
        await using var fixture = new Fixture(); await fixture.Initialize(hooks);
        var operation = await fixture.Enqueue();
        for (var stage = 0; stage < 10; stage++)
        {
            Assert.True(await fixture.Executor.ExecuteOneAsync(operation.Id, default));
            Assert.Equal("WaitingOwners", (await fixture.Status(operation.Id)).State);
        }
        var status = await fixture.Status(operation.Id);
        Assert.Equal("WaitingOwners", status.State);
        Assert.All(status.Owners, x =>
        {
            Assert.Equal(RebuildInfrastructureBridge.MissingReason, x.SafeMissingCapability);
            Assert.Empty(x.EvidenceDigests);
        });
        Assert.All(hooks, x => Assert.Equal(0, x.Calls));
        // Validate all ten typed stages independently, not as a fake ROOT visibility publication.
        foreach (var owner in SetupComposition.Owners) await ValidateFakeSequence(owner);
    }

    [Theory]
    [InlineData(RebuildStage.Prepare)]
    [InlineData(RebuildStage.Drain)]
    [InlineData(RebuildStage.CatchUp)]
    [InlineData(RebuildStage.Release)]
    public async Task MissingOrUnsafeTerminalProofFailsWithoutFakeCompletion(RebuildStage rejectStage)
    {
        var hooks = SetupComposition.Owners.Select(x => new FakeOwner(x) { RejectStage = rejectStage }).ToArray();
        await using var fixture = new Fixture(); await fixture.Initialize(hooks);
        var operation = await fixture.Enqueue();
        for (var i = 0; i <= (int)rejectStage; i++) await fixture.Executor.ExecuteOneAsync(operation.Id, default);
        var status = await fixture.Status(operation.Id);
        Assert.Equal("WaitingOwners", status.State);
        Assert.All(status.Owners, x =>
        {
            Assert.Equal(RebuildInfrastructureBridge.MissingReason, x.SafeMissingCapability);
            Assert.Empty(x.EvidenceDigests);
        });
        Assert.All(hooks, x => Assert.Equal(0, x.Calls));
        // Preserve the defensive rejection assertion even though missing infrastructure correctly
        // prevents the legacy executor from reaching any owner stage.
        await ValidateFakeSequence(SetupComposition.Owners[0], rejectStage);
    }

    private static async Task ValidateFakeSequence(string owner, RebuildStage? rejectStage = null)
    {
        var hook = new FakeOwner(owner) { RejectStage = rejectStage };
        var generation = Guid.NewGuid();
        var binding = new RebuildBinding(Guid.NewGuid(), generation, Guid.NewGuid(), RebuildMode.TenantGlobalCatalog,
            owner, hook.Manifest.Hash(), Guid.Empty, generation, 7, 0, 1);
        var prior = new List<RebuildProof>();
        foreach (var stage in Enum.GetValues<RebuildStage>())
        {
            binding = binding with { CutoverHead = stage >= RebuildStage.Deltas ? 7 : 0,
                FinalHead = stage >= RebuildStage.CatchUp ? 7 : 0 };
            var expected = stage is RebuildStage.Replay or RebuildStage.Verify or RebuildStage.Deltas
                ? hook.ExpectedEvidence(binding) : null;
            var context = new RebuildContext(binding, stage, 0, 100, prior.ToArray(), hook.Manifest, expected);
            var result = await hook.ExecuteAsync(context, default);
            if (stage == rejectStage)
            {
                Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, result));
                return;
            }
            RebuildProofs.Validate(context, result);
            Assert.NotNull(result.Proof);
            prior.Add(result.Proof!);
            binding = binding with { OldEpoch = result.Proof!.Binding.OldEpoch };
        }
        Assert.Null(rejectStage);
        Assert.Equal(10, prior.Count);
        Assert.IsType<PreparedCutoverRebuildProof>(prior[(int)RebuildStage.Cutover]);
    }

    [Fact]
    public async Task ScopePermissionCompanyTargetAndStrongEtagsAreEnforced()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        await Assert.ThrowsAsync<ApiException>(() => fixture.Enqueue("Company"));
        var operation = await fixture.Enqueue();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
        Assert.Throws<ApiException>(() => new ProjectionRebuildOperations(db, new Actor { Allowed = false }, protection).Authorize());
        await Assert.ThrowsAsync<ApiException>(() => new ProjectionRebuildOperations(db, new Actor(), protection).StatusAsync(operation.Id, default));
        await using var tx = await db.Database.BeginTransactionAsync();
        var operations = scope.ServiceProvider.GetRequiredService<ProjectionRebuildOperations>();
        var http = new DefaultHttpContext();
        Assert.Equal(428, (await Assert.ThrowsAsync<ApiException>(() => operations.ControlAsync(operation.Id, true, http, default))).Status);
        http.Request.Headers.IfMatch = "\"999\"";
        Assert.Equal(412, (await Assert.ThrowsAsync<ApiException>(() => operations.ControlAsync(operation.Id, true, http, default))).Status);
        http.Request.Headers.IfMatch = "\"1\"";
        var cancelled = await operations.ControlAsync(operation.Id, true, http, default);
        Assert.True(cancelled.CancellationRequested);
        await tx.CommitAsync();
        await fixture.Executor.ExecuteOneAsync(operation.Id, default);
        Assert.Equal("Cancelled", (await fixture.Status(operation.Id)).State);
    }

    [Fact]
    public async Task RetryPreservesGenerationEvidenceAndAppendsAudit()
    {
        await using var fixture = new Fixture(); await fixture.Initialize();
        var operation = await fixture.Enqueue();
        await fixture.Executor.ExecuteOneAsync(operation.Id, default);
        var waiting = await fixture.Status(operation.Id);
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var http = new DefaultHttpContext(); http.Request.Headers.IfMatch = "\"" + waiting.Version + "\"";
        var retried = await scope.ServiceProvider.GetRequiredService<ProjectionRebuildOperations>().ControlAsync(operation.Id, false, http, default);
        Assert.Equal("Pending", retried.State);
        Assert.Equal(operation.Generation, retried.Generation);
        Assert.True(await db.Set<ProjectionRebuildAudit>().AnyAsync(x => x.OperationId == operation.Id && x.Action == "RetryRequested"));
        await tx.CommitAsync();
    }

    [Fact]
    public void CrossScopeStaleAndConflictingBindingsAreRejected()
    {
        var generation = Guid.NewGuid();
        var binding = new RebuildBinding(Guid.NewGuid(), generation, Guid.NewGuid(), RebuildMode.TenantGlobalCatalog,
            "Inventory.Items", RebuildProofs.Digest([]), Guid.Empty, generation, 7, 0, 1);
        var context = new RebuildContext(binding, RebuildStage.Prepare, 0, 100, []);
        var valid = new PrepareRebuildProof(binding with { OldEpoch = Guid.NewGuid() }, generation, generation);
        RebuildProofs.Validate(context, new(0, true, valid));
        foreach (var wrong in new[] { valid with { Binding = valid.Binding with { TenantId = Guid.NewGuid() } },
            valid with { Binding = valid.Binding with { OperationId = Guid.NewGuid() } },
            valid with { Binding = valid.Binding with { ClaimNumber = 2 } },
            valid with { ReceiptGeneration = Guid.NewGuid() } })
            Assert.Throws<InvalidOperationException>(() => RebuildProofs.Validate(context, new(0, true, wrong)));
    }

    [Fact]
    public void GzipReplayPayloadRequiresWhitelistedTypeScopeAndBothSizeBounds()
    {
        var owner = new FakeOwner("Inventory.Items");
        var tenant = Guid.NewGuid();
        byte[] Encode(byte[] bytes)
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Fastest, true)) gzip.Write(bytes);
            return output.ToArray();
        }
        var payload = Encode(Encoding.UTF8.GetBytes("{\"TenantId\":\"" + tenant + "\",\"CompanyId\":\"" + Guid.Empty + "\"}"));
        _ = ProjectionRebuildPayload.Decode(owner.Manifest, "Contract.Reference.V1", "Contract.ReferenceV1, Contracts", payload, tenant);
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPayload.Decode(owner.Manifest, "Contract.Reference.V1", "arbitrary, assembly", payload, tenant));
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPayload.Decode(owner.Manifest, "Contract.Reference.V1", "Contract.ReferenceV1, Contracts", payload, Guid.NewGuid()));
        foreach (var oversized in new[] { new byte[ProjectionRebuildPayload.MaximumBytes + 1], Encode(new byte[ProjectionRebuildPayload.MaximumBytes + 1]) })
            Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPayload.Decode(owner.Manifest, "Contract.Reference.V1", "Contract.ReferenceV1, Contracts", oversized, tenant));
    }

    [Fact]
    public void ManifestRejectsCommandsSagasAndForeignOwnerPrefix()
    {
        foreach (var role in new[] { RebuildHandlerRole.Command, RebuildHandlerRole.Saga })
            Assert.Throws<InvalidOperationException>(() => new RebuildManifest("Inventory.Items",
                [new("OberstoneERP.Modules.Inventory.Items.Handler", "Event", "Event, Contract", role)]).Hash());
        Assert.Throws<InvalidOperationException>(() => new RebuildManifest("Inventory.Items",
            [new("OberstoneERP.Modules.Finance.Common.Handler", "Event", "Event, Contract", RebuildHandlerRole.Projection)]).Hash());
    }
}
