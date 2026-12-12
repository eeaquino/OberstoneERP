using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed class RootTenantProjectionVisibility
{
    public Guid TenantId { get; set; }
    public Guid GenerationId { get; set; } = ProjectionGenerations.Legacy;
    public long Version { get; set; } = 1;
}
public sealed class ProjectionEpochOperation
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid OldGeneration { get; set; }
    public Guid NewGeneration { get; set; }
    public string ParticipantsJson { get; set; } = "[]";
    public bool Published { get; set; }
}
public sealed class ProjectionModuleEpoch
{
    public Guid TenantId { get; set; }
    public string Owner { get; set; } = "";
    public Guid OperationId { get; set; }
    public Guid StandbyGeneration { get; set; }
    public long GreatestClaim { get; set; }
    public bool Fenced { get; set; }
    public Guid GateToken { get; set; }
    public long Version { get; set; } = 1;
    public bool Prepared { get; set; }
    public long DrainedThrough { get; set; } = -1;
    public long PreparedThrough { get; set; } = -1;
    public string PreparedDigest { get; set; } = "";
}
public sealed class ProjectionGenerationReceipt : ProjectionReceiptEntity
{
    public string Consumer { get; set; } = "";
    public string Effect { get; set; } = "";
    public Guid EventId { get; set; }
    public string PayloadHash { get; set; } = "";
    public DateTimeOffset ProcessedAt { get; set; }
}
public static class ProjectionEpochModel
{
    public static ModelBuilder AddProjectionEpochRuntimeEntities(this ModelBuilder model)
    {
        model.Entity<RootTenantProjectionVisibility>(b => { b.ToTable("__Setup_ProjectionVisibility"); b.HasKey(x => x.TenantId); b.Property(x => x.GenerationId).ValueGeneratedNever(); b.Property(x => x.Version).IsConcurrencyToken(); });
        model.Entity<ProjectionEpochOperation>(b => { b.ToTable("__Setup_ProjectionOperations"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever(); b.HasIndex(x => new { x.TenantId, x.NewGeneration }).IsUnique(); });
        model.Entity<ProjectionModuleEpoch>(b => { b.ToTable("__Setup_ProjectionModuleEpochs"); b.HasKey(x => new { x.TenantId, x.Owner }); b.Property(x => x.Owner).HasMaxLength(120); b.Property(x => x.Version).IsConcurrencyToken(); b.Property(x => x.PreparedDigest).HasMaxLength(64); });
        ProjectionModel.ConfigureReceipt(model.Entity<ProjectionGenerationReceipt>(), "__Setup_ProjectionGenerationReceipts");
        model.Entity<ProjectionGenerationReceipt>().Property(x => x.Consumer).HasMaxLength(120);
        model.Entity<ProjectionGenerationReceipt>().Property(x => x.Effect).HasMaxLength(64);
        model.Entity<ProjectionGenerationReceipt>().Property(x => x.PayloadHash).HasMaxLength(64);
        model.Entity<ProjectionGenerationReceipt>().HasIndex(x => new { x.TenantId, x.CompanyId, x.GenerationId, x.Consumer, x.Effect, x.EventId }).IsUnique();
        return model;
    }
}

/// <summary>Scoped durable primitives, not the ten-stage orchestrator. Every mutation joins/owns a Serializable transaction.</summary>
public sealed class ProjectionEpochRuntime(DbContext db, IEnumerable<IProjectionGenerationVerifier>? verifiers = null,
    Func<IEnumerable<IProjectionGenerationVerifier>>? verifierFactory = null, IServiceProvider? services = null) : IProjectionEpochRuntime
{
    private ProjectionExecutionScope? current;
    public ProjectionExecutionScope? Current => current;
    public DbContext Context => db;
    public async Task<T> WithWorkerLeaseAsync<T>(ProjectionRebuildWorkerLease lease, Func<Task<T>> action, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(lease); ArgumentNullException.ThrowIfNull(action);
        T result = default!;
        await Mutate(async () => { await ProjectionEffectLease.AssertAsync(db, lease.OperationId, lease, ct); result = await action(); await ProjectionEffectLease.AssertAsync(db, lease.OperationId, lease, ct); }, ct);
        return result;
    }
    public Task WithWorkerLeaseAsync(ProjectionRebuildWorkerLease lease, Func<Task> action, CancellationToken ct = default) =>
        WithWorkerLeaseAsync(lease, async () => { await action(); return true; }, ct);
    public Task GuardedBeginAsync(Guid op, Guid tenant, Guid generation, IReadOnlyCollection<ProjectionParticipant> participants, ProjectionRebuildWorkerLease lease, CancellationToken ct = default)
    {
        ProjectionEffectLease.Binding(lease, op, tenant, generation, lease.ClaimNumber);
        return WithWorkerLeaseAsync(lease, () => BeginAsync(op, tenant, generation, participants, ct), ct);
    }
    public Task GuardedPrepareStandbyAsync(Guid op, string owner, long claim, ProjectionRebuildWorkerLease lease, CancellationToken ct = default) => WithWorkerLeaseAsync(lease, () => PrepareStandbyAsync(op, owner, claim, ct), ct);
    public Task<Guid> GuardedFenceAsync(Guid op, string owner, long claim, ProjectionRebuildWorkerLease lease, CancellationToken ct = default) => WithWorkerLeaseAsync(lease, () => FenceAsync(op, owner, claim, ct), ct);
    public Task GuardedMarkPreparedAsync(Guid op, string owner, long claim, Guid token, long head, string digest, ProjectionRebuildWorkerLease lease, CancellationToken ct = default) => WithWorkerLeaseAsync(lease, () => MarkPreparedAsync(op, owner, claim, token, head, digest, ct), ct);
    public Task GuardedPublishTenantEpochAsync(Guid op, long head, ProjectionRebuildWorkerLease lease, CancellationToken ct = default) => WithWorkerLeaseAsync(lease, () => PublishTenantEpochAsync(op, head, ct), ct);
    public Task GuardedRecoverPublishedClaimAsync(Guid op, string owner, long previous, long next, Guid token, ProjectionRebuildWorkerLease lease, CancellationToken ct = default) => WithWorkerLeaseAsync(lease, () => RecoverPublishedClaimAsync(op, owner, previous, next, token, ct), ct);
    public async Task<Guid> CurrentGenerationAsync(Guid tenantId, CancellationToken ct = default)
    {
        Tenant(tenantId);
        return await db.Set<RootTenantProjectionVisibility>().AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => (Guid?)x.GenerationId).SingleOrDefaultAsync(ct) ?? ProjectionGenerations.Legacy;
    }
    public async Task BeginAsync(Guid operationId, Guid tenantId, Guid generationId,
        IReadOnlyCollection<ProjectionParticipant> participants, CancellationToken ct = default)
    {
        Tenant(tenantId); Identity(operationId); Identity(generationId);
        if (generationId == ProjectionGenerations.Legacy || participants.Count is < 1 or > 64 || participants.DistinctBy(x => x.Owner).Count() != participants.Count)
            throw new InvalidOperationException("Invalid projection operation participants/generation.");
        foreach (var participant in participants) participant.Validate();
        var manifest = JsonSerializer.Serialize(participants.OrderBy(x => x.Owner, StringComparer.Ordinal));
        await Mutate(async () =>
        {
            await ProjectionEffectLease.CheckAsync(db, operationId, ct);
            var pointer = await Pointer(tenantId, ct);
            var existing = await db.Set<ProjectionEpochOperation>().FindAsync([operationId], ct);
            if (existing is not null)
            {
                if (existing.TenantId != tenantId || existing.NewGeneration != generationId || existing.ParticipantsJson != manifest) throw new InvalidOperationException("Operation identity is immutable.");
                return;
            }
            if (generationId == pointer.GenerationId) throw new InvalidOperationException("Standby must differ from the live generation.");
            db.Add(new ProjectionEpochOperation { Id = operationId, TenantId = tenantId, NewGeneration = generationId, OldGeneration = pointer.GenerationId, ParticipantsJson = manifest });
            await db.SaveChangesAsync(ct);
        }, ct);
    }
    public async Task PrepareStandbyAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct = default) => await Mutate(async () =>
    {
        await ProjectionEffectLease.CheckAsync(db, operationId, ct, claimNumber);
        var op = await Operation(operationId, owner, ct);
        var gate = await Gate(op.TenantId, owner, ct);
        if (op.Published) throw new InvalidOperationException("Published operations cannot prepare another standby.");
        if (gate.OperationId != Guid.Empty && gate.OperationId != operationId) throw new InvalidOperationException("Another operation owns the module gate.");
        if (gate.OperationId == Guid.Empty) gate.GreatestClaim = 0;
        Claim(gate, claimNumber);
        gate.OperationId = operationId; gate.StandbyGeneration = op.NewGeneration; gate.Version++;
        await db.SaveChangesAsync(ct);
    }, ct);

    public async Task<IDisposable> EnterCurrentEventAsync(string owner, Guid tenantId, Guid companyId, CancellationToken ct = default)
    {
        Owner(owner); Tenant(tenantId);
        return Enter(new(owner, tenantId, companyId, await CurrentGenerationAsync(tenantId, ct), ProjectionExecutionKind.CurrentEvent, Guid.Empty, 0, AllCompanies: companyId == Guid.Empty));
    }
    public async Task<IDisposable> EnterStandbyAsync(Guid operationId, string owner, Guid companyId, long claimNumber, CancellationToken ct = default)
    {
        var op = await Operation(operationId, owner, ct);
        var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == op.TenantId && x.Owner == owner, ct);
        if (op.Published || gate is null || gate.OperationId != operationId || gate.StandbyGeneration != op.NewGeneration || gate.GreatestClaim != claimNumber)
            throw new InvalidOperationException("The standby worker has no current durable claim.");
        return Enter(new(owner, op.TenantId, companyId, op.NewGeneration, ProjectionExecutionKind.StandbyReplay, operationId, claimNumber));
    }
    public async Task<IDisposable> EnterDerivedExportAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct = default)
    {
        var op = await Operation(operationId, owner, ct);
        var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == op.TenantId && x.Owner == owner, ct);
        if (op.Published || gate is null || gate.OperationId != operationId || gate.StandbyGeneration != op.NewGeneration || gate.GreatestClaim != claimNumber)
            throw new InvalidOperationException("Derived export requires the exact durable standby claim.");
        return Enter(new(owner, op.TenantId, Guid.Empty, op.NewGeneration, ProjectionExecutionKind.DerivedExportReconciliation, operationId, claimNumber, true));
    }
    /// <summary>Root-only primitive for pure log catch-up after publication while EVERY prepared owner fence remains held.
    /// Caller must own the actual batch transaction; this does not authenticate a final head or authorize release.</summary>
    public async Task<IDisposable> EnterPostPublicationCatchUpAsync(Guid operationId, string owner, Guid companyId,
        long claimNumber, Guid gateToken, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Published catch-up requires the actual independent owner batch transaction.");
        var op = await PublishedHeldOperation(operationId, owner, claimNumber, gateToken, ct);
        return Enter(new(owner, op.TenantId, companyId, op.NewGeneration, ProjectionExecutionKind.StandbyReplay,
            operationId, claimNumber, companyId == Guid.Empty));
    }
    /// <summary>Read-only final verification scope, bound to the genuinely published pointer and all held prepared gates.
    /// A private readonly transaction is rolled back on scope exit if the caller does not already own one.</summary>
    public async Task<IDisposable> EnterPostPublicationVerificationAsync(Guid operationId, string owner,
        long claimNumber, Guid gateToken, CancellationToken ct = default)
    {
        var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            var op = await PublishedHeldOperation(operationId, owner, claimNumber, gateToken, ct);
            var scope = Enter(new(owner, op.TenantId, Guid.Empty, op.NewGeneration, ProjectionExecutionKind.DerivedExportReconciliation, operationId, claimNumber, true));
            return new Exit(() => { scope.Dispose(); transaction?.Dispose(); });
        }
        catch { if (transaction is not null) await transaction.DisposeAsync(); throw; }
    }
    /// <summary>Infrastructure retry claim CAS after publication. Never resets Prepared, pointer, fence token or progress.
    /// Root worker lease authentication remains the operator bridge's responsibility.</summary>
    public Task RecoverPublishedClaimAsync(Guid operationId, string owner, long previousClaim, long newClaim,
        Guid gateToken, CancellationToken ct = default) => Mutate(async () =>
    {
        await ProjectionEffectLease.CheckAsync(db, operationId, ct, newClaim);
        if (newClaim <= previousClaim) throw new InvalidOperationException("Published recovery must advance the durable claim.");
        var op = await PublishedHeldOperation(operationId, owner, previousClaim, gateToken, ct);
        var gate = await Gate(op.TenantId, owner, ct);
        gate.GreatestClaim = newClaim; gate.Version++; await db.SaveChangesAsync(ct);
    }, ct);
    private async Task<ProjectionEpochOperation> PublishedHeldOperation(Guid operationId, string owner, long claim,
        Guid token, CancellationToken ct)
    {
        var op = await Operation(operationId, owner, ct);
        if (!op.Published || token == Guid.Empty) throw new InvalidOperationException("The exact published operation and nonempty owner gate token are required.");
        var pointer = await Pointer(op.TenantId, ct);
        if (pointer.GenerationId != op.NewGeneration) throw new InvalidOperationException("The tenant pointer no longer names this published epoch.");
        foreach (var participant in Participants(op).OrderBy(x => x.Owner, StringComparer.Ordinal))
        {
            var gate = await Gate(op.TenantId, participant.Owner, ct);
            if (gate.OperationId != op.Id || gate.StandbyGeneration != op.NewGeneration || !gate.Fenced || !gate.Prepared ||
                gate.GateToken == Guid.Empty || gate.DrainedThrough < 0 || gate.PreparedThrough < 0 || !RebuildProofs.IsDigest(gate.PreparedDigest))
                throw new InvalidOperationException("Every durable participant must still hold its exact prepared/fenced epoch gate.");
            if (participant.Owner == owner && (gate.GreatestClaim != claim || gate.GateToken != token))
                throw new InvalidOperationException("The published owner worker has a stale claim or wrong gate token.");
        }
        return op;
    }
    internal async Task<IDisposable> EnterExportAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct)
    {
        var op = await Operation(operationId, owner, ct);
        await LockClaim(operationId, owner, claimNumber, ct);
        // Bind the declared export target, not a foreign projection read epoch. FrozenExport is
        // deliberately non-fixed: any projection read still inherits the published visibility mask.
        return Enter(new(owner, op.TenantId, Guid.Empty, op.NewGeneration, ProjectionExecutionKind.FrozenExport, operationId, claimNumber, true));
    }
    // Not on the owner-facing interface: only the coordinator may install sealed provenance.
    internal async Task<IDisposable> EnterValidatedImportAsync(Guid operationId, string consumerOwner,
        Guid tenantId, Guid companyId, Guid generationId, long claimNumber, ProjectionImportProvenance provenance, CancellationToken ct)
    {
        var op = await Operation(operationId, consumerOwner, ct);
        if (op.Published || op.TenantId != tenantId || op.NewGeneration != generationId)
            throw new InvalidOperationException("Sealed import belongs to another operation/tenant/epoch.");
        await LockClaim(operationId, consumerOwner, claimNumber, ct);
        return Enter(new(consumerOwner, tenantId, companyId, generationId, ProjectionExecutionKind.StandbyReplay,
            operationId, claimNumber, false, provenance));
    }
    private IDisposable Enter(ProjectionExecutionScope scope)
    {
        if (current is not null) throw new InvalidOperationException("Projection execution scopes cannot nest.");
        current = scope; return new Exit(() => current = null);
    }
    private sealed class Exit(Action action) : IDisposable { private Action? exit = action; public void Dispose() => Interlocked.Exchange(ref exit, null)?.Invoke(); }

    /// <summary>Called inside the owner's actual write transaction, BEFORE action or publisher flushing.</summary>
    public async Task GuardWriteAsync(string owner, Guid tenantId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Write gate requires the actual business transaction.");
        if (current?.ReadOnly == true) throw new InvalidOperationException("Frozen source export is read-only.");
        if (current?.IsStandby == true) { await LockClaim(current.OperationId, owner, current.ClaimNumber, ct); return; }
        var gate = await Gate(tenantId, owner, ct);
        if (gate.Fenced) throw new InvalidOperationException("The owner is fenced for controlled rebuild.");
        if (current is not null && current.GenerationId != await CurrentGenerationAsync(tenantId, ct))
            throw new InvalidOperationException("The current-event execution epoch changed; retry in a fresh trusted scope.");
    }
    public async Task<Guid> FenceAsync(Guid operationId, string owner, long claimNumber, CancellationToken ct = default)
    {
        Guid token = Guid.Empty;
        await Mutate(async () =>
        {
            var gate = await LockClaim(operationId, owner, claimNumber, ct);
            if (!gate.Fenced) { gate.Fenced = true; gate.GateToken = Guid.NewGuid(); gate.Version++; await db.SaveChangesAsync(ct); }
            token = gate.GateToken;
        }, ct);
        return token;
    }
    /// <summary>Drain proof is derived from actual owned outbox envelopes by the coordinator, never supplied as a count.</summary>
    internal async Task RecordDrainAsync(Guid operationId, string owner, long claim, Guid gateToken, long logHead, CancellationToken ct)
    {
        var gate = await LockClaim(operationId, owner, claim, ct);
        if (!gate.Fenced || gate.GateToken != gateToken || logHead < 0) throw new InvalidOperationException("A valid fence is required.");
        gate.DrainedThrough = logHead; gate.Version++; await db.SaveChangesAsync(ct);
    }
    public async Task MarkPreparedAsync(Guid operationId, string owner, long claimNumber, Guid gateToken,
        long requiredHead, string expectedDigest, CancellationToken ct = default) => await Mutate(async () =>
    {
        if (!RebuildProofs.IsDigest(expectedDigest) || requiredHead < 0) throw new InvalidOperationException("Invalid verification binding.");
        var op = await Operation(operationId, owner, ct);
        var gate = await LockClaim(operationId, owner, claimNumber, ct);
        if (!gate.Fenced || gate.GateToken != gateToken || gate.DrainedThrough < requiredHead) throw new InvalidOperationException("Owner must be fenced and actually drained before preparing cutover.");
        var verifier = (verifierFactory?.Invoke() ?? verifiers ?? []).SingleOrDefault(x => x.Owner == owner) ?? throw new InvalidOperationException("MissingProjectionVerifier");
        using var scope = await EnterDerivedExportAsync(operationId, owner, claimNumber, ct);
        var observed = await verifier.VerifyAsync(op.TenantId, op.NewGeneration, ct);
        if (observed.RowCount < 0 || observed.AppliedThrough < requiredHead || observed.Digest != expectedDigest) throw new InvalidOperationException("Standby verification did not match the frozen/delta evidence.");
        gate.Prepared = true; gate.PreparedThrough = observed.AppliedThrough; gate.PreparedDigest = observed.Digest; gate.Version++;
        await db.SaveChangesAsync(ct);
    }, ct);
    public async Task PublishTenantEpochAsync(Guid operationId, long requiredHead, CancellationToken ct = default) => await Mutate(async () =>
    {
        await ProjectionEffectLease.CheckAsync(db, operationId, ct);
        if (await ProjectionEffectLease.EnrolledAsync(db, operationId, ct))
        {
            var lease = ProjectionEffectLease.Current(db, operationId) ?? throw new InvalidOperationException("V2PublicationRequiresWorkerLease");
            if (db is not OberstoneDbContext root || services is null) throw new InvalidOperationException("V2PublicationRequiresScopedRootServices");
            var proof = await root.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operationId && x.Phase == SourceOnlyPublicationPhase.Prepared, ct);
            await ProjectionSourceOnlyPublicationCoordinator.ReadAuthenticatedEvidenceAsync(root, services, operationId, lease.ClaimNumber, SourceOnlyPublicationPhase.Prepared, proof.RequiredHead, ct);
            if (requiredHead != proof.RequiredHead) throw new InvalidOperationException("V2PublicationHeadMustMatchActualAuthenticatedSourcePreparation");
            var durable = await root.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == operationId, ct);
            foreach (var participant in Participants(durable).Where(x => !x.SourceOnly))
            {
                var selection = await root.Set<ProjectionDatasetSelection>().AsNoTracking().SingleAsync(x => x.OperationId == operationId && x.ConsumerOwner == participant.Owner && x.GenerationId == durable.NewGeneration, ct);
                var dataset = await root.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == selection.DatasetId, ct);
                if (!dataset.Sealed || dataset.InitialDatasetId != Guid.Empty || dataset.OperationId != operationId || dataset.TenantId != durable.TenantId || dataset.GenerationId != durable.NewGeneration || dataset.ConsumerOwner != participant.Owner || dataset.Head != proof.RequiredHead)
                    throw new InvalidOperationException("V2PublicationRequiresEverySelectedCanonicalInitialRangeAtTheAuthenticatedCut");
            }
        }
        var op = await db.Set<ProjectionEpochOperation>().SingleAsync(x => x.Id == operationId, ct);
        var pointer = await Pointer(op.TenantId, ct);
        if (op.Published) { if (pointer.GenerationId != op.NewGeneration) throw new InvalidOperationException("Published pointer diverged."); return; }
        if (pointer.GenerationId != op.OldGeneration) throw new InvalidOperationException("Live epoch compare-and-swap failed.");
        foreach (var participant in Participants(op))
        {
            var gate = await Gate(op.TenantId, participant.Owner, ct);
            if (gate.OperationId != operationId || gate.StandbyGeneration != op.NewGeneration || !gate.Fenced || !gate.Prepared ||
                gate.PreparedThrough < requiredHead || gate.DrainedThrough < requiredHead || !RebuildProofs.IsDigest(gate.PreparedDigest))
                throw new InvalidOperationException("Every participant must have durable prepared/fenced/drained CAS evidence.");
        }
        // ONE pointer controls every owner query. Preparing individual owners never changes visibility.
        pointer.GenerationId = op.NewGeneration; pointer.Version++; op.Published = true;
        await db.SaveChangesAsync(ct);
    }, ct);
    public async Task ReleaseAsync(Guid operationId, string owner, long claim, Guid gateToken, CancellationToken ct = default) => await Mutate(async () =>
    {
        if (await ProjectionEffectLease.EnrolledAsync(db, operationId, ct)) throw new InvalidOperationException("V2ReleaseRequiresClaimedFinalizer");
        var op = await Operation(operationId, owner, ct);
        var gate = await LockClaim(operationId, owner, claim, ct);
        if (!op.Published || await CurrentGenerationAsync(op.TenantId, ct) != op.NewGeneration || !gate.Prepared || !gate.Fenced || gate.GateToken != gateToken)
            throw new InvalidOperationException("Only a published, prepared owner may release its exact gate.");
        gate.Fenced = false; gate.OperationId = Guid.Empty; gate.StandbyGeneration = Guid.Empty; gate.GateToken = Guid.Empty;
        gate.Prepared = false; gate.PreparedThrough = -1; gate.DrainedThrough = -1; gate.PreparedDigest = ""; gate.Version++;
        await db.SaveChangesAsync(ct);
    }, ct);
    internal async Task<ProjectionModuleEpoch> LockClaim(Guid operationId, string owner, long claimNumber, CancellationToken ct)
    {
        await ProjectionEffectLease.CheckAsync(db, operationId, ct, claimNumber);
        var op = await Operation(operationId, owner, ct);
        var gate = await Gate(op.TenantId, owner, ct);
        if (gate.OperationId != operationId || gate.StandbyGeneration != op.NewGeneration || gate.GreatestClaim != claimNumber)
            throw new InvalidOperationException("Stale projection operation/claim.");
        return gate;
    }
    private static void Claim(ProjectionModuleEpoch gate, long claim)
    {
        if (claim <= 0 || claim < gate.GreatestClaim) throw new InvalidOperationException("Stale projection claim.");
        gate.GreatestClaim = claim;
    }
    private async Task<ProjectionEpochOperation> Operation(Guid id, string owner, CancellationToken ct)
    {
        Identity(id); Owner(owner);
        var op = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == id, ct);
        if (!Participants(op).Any(x => x.Owner == owner)) throw new InvalidOperationException("Owner is not a participant.");
        return op;
    }
    private static ProjectionParticipant[] Participants(ProjectionEpochOperation op) => JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson) ?? throw new InvalidOperationException("Invalid durable manifest.");
    private async Task<RootTenantProjectionVisibility> Pointer(Guid tenant, CancellationToken ct)
    {
        await db.Set<RootTenantProjectionVisibility>().Where(x => x.TenantId == tenant).ExecuteUpdateAsync(s => s.SetProperty(x => x.Version, x => x.Version), ct);
        var row = await db.Set<RootTenantProjectionVisibility>().SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        if (row is null) { row = new() { TenantId = tenant }; db.Add(row); await db.SaveChangesAsync(ct); }
        else await db.Entry(row).ReloadAsync(ct);
        return row;
    }
    private async Task<ProjectionModuleEpoch> Gate(Guid tenant, string owner, CancellationToken ct)
    {
        Tenant(tenant); Owner(owner);
        await db.Set<ProjectionModuleEpoch>().Where(x => x.TenantId == tenant && x.Owner == owner).ExecuteUpdateAsync(s => s.SetProperty(x => x.Version, x => x.Version), ct);
        var row = await db.Set<ProjectionModuleEpoch>().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Owner == owner, ct);
        if (row is null) { row = new() { TenantId = tenant, Owner = owner }; db.Add(row); await db.SaveChangesAsync(ct); }
        else await db.Entry(row).ReloadAsync(ct);
        return row;
    }
    internal async Task Mutate(Func<Task> action, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) { await action(); return; }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try { await action(); await tx.CommitAsync(ct); }
        catch { await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); throw; }
    }
    public static Guid ReceiptId(string consumer, string effect, Guid eventId) => new(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { consumer, effect, eventId }))).AsSpan(0, 16));
    private static void Tenant(Guid id) { if (id == Guid.Empty) throw new InvalidOperationException("A trusted tenant is required."); }
    private static void Identity(Guid id) { if (id == Guid.Empty) throw new InvalidOperationException("A durable identity is required."); }
    private static void Owner(string owner) { if (string.IsNullOrWhiteSpace(owner) || owner.Length > 120) throw new InvalidOperationException("Invalid owner."); }
}
