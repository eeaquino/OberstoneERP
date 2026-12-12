using System.Data;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public enum ProjectionDrainPhase { Initial, Final }
public enum ProjectionFenceDrainState { WaitingOutbox, Drained }
public sealed record ProjectionFencedSource(string Owner, string ManifestDigest, Guid GateToken);
public sealed class ProjectionFenceDrainEvidence
{
    public Guid OperationId { get; set; }
    public ProjectionDrainPhase Phase { get; set; }
    public Guid TenantId { get; set; }
    public Guid NewGeneration { get; set; }
    public string ParticipantManifestDigest { get; set; } = "";
    public string SourceManifestDigest { get; set; } = "";
    public string GatesJson { get; set; } = "[]";
    public string GatesDigest { get; set; } = "";
    public long LogHead { get; set; }
    public long CreationClaim { get; set; }
    public long RecordedUtcTicks { get; set; }
    public string BindingDigest { get; set; } = "";
}
public sealed record ProjectionFenceDrainResult(ProjectionFenceDrainState State,
    ProjectionFenceDrainEvidence? Evidence, int ScannedRows, int PendingRows, string? SafeReason = null);
public static class ProjectionFenceDrainModel
{
    public static ModelBuilder AddProjectionFenceDrainEntities(this ModelBuilder model)
    {
        model.Entity<ProjectionFenceDrainEvidence>(b =>
        {
            b.ToTable("__Setup_ProjectionFenceDrainEvidence"); b.HasKey(x => new { x.OperationId, x.Phase });
            b.Property(x => x.OperationId).ValueGeneratedNever();
            b.Property(x => x.ParticipantManifestDigest).HasMaxLength(64); b.Property(x => x.SourceManifestDigest).HasMaxLength(64);
            b.Property(x => x.GatesDigest).HasMaxLength(64); b.Property(x => x.BindingDigest).HasMaxLength(64);
            b.Property(x => x.GatesJson).HasMaxLength(32768); b.HasIndex(x => new { x.TenantId, x.NewGeneration });
        });
        return model;
    }
    public static IServiceCollection AddProjectionFenceDrainInfrastructure(this IServiceCollection services)
    { services.TryAddSingleton<ProjectionFenceDrainCoordinator>(); return services; }
}

/// <summary>Finite actual-root infrastructure barrier, NOT a full rebuild orchestrator or capability claim.
/// Source writes serialize against the runtime gates. The actual relay remains free to publish held outbox rows.</summary>
public sealed class ProjectionFenceDrainCoordinator(IServiceScopeFactory scopes)
{
    public const int MaximumRows = 1000;
    public const int MaximumPayloadBytes = 1024 * 1024;
    private static readonly MethodInfo Deserialize = typeof(IEventSerializer).GetMethods()
        .Single(x => x.Name == "DeserializePayload" && x.IsGenericMethodDefinition);

    public static IReadOnlyList<ProjectionParticipant> RequiredParticipants(IServiceProvider services)
    {
        var source = ClosedSources(services);
        var roles = services.GetServices<ProjectionHandlerRegistration>().Distinct().ToArray();
        return SetupComposition.Owners.OrderBy(x => x, StringComparer.Ordinal).Select(owner =>
        {
            var count = roles.Count(x => x.Owner == owner && x.Role == RebuildHandlerRole.Projection);
            return new ProjectionParticipant(owner, count == 0 ? PublisherDigest(owner, source) :
                ConsumerDigest(services, owner, roles), count, count == 0);
        }).ToArray();
    }
    public static string SourceOnlyParticipantManifestDigest(IServiceProvider services, string owner) =>
        PublisherDigest(owner, ClosedSources(services));

    /// <summary>Readonly authentication of the original H0 evidence. Later genuine source publication may
    /// advance gate.DrainedThrough; this immutable initial proof, not that mutable marker, binds snapshots.</summary>
    public static Task<ProjectionFenceDrainEvidence> ReadInitialEvidenceAsync(OberstoneDbContext db,
        IServiceProvider sp, Guid operationId, long currentClaim, CancellationToken ct = default) =>
        ReadEvidence(db, sp, operationId, currentClaim, ProjectionDrainPhase.Initial, ct);
    public static Task<ProjectionFenceDrainEvidence> ReadFinalEvidenceAsync(OberstoneDbContext db,
        IServiceProvider sp, Guid operationId, long currentClaim, CancellationToken ct = default) =>
        ReadEvidence(db, sp, operationId, currentClaim, ProjectionDrainPhase.Final, ct);
    private static async Task<ProjectionFenceDrainEvidence> ReadEvidence(OberstoneDbContext db, IServiceProvider sp,
        Guid operationId, long claim, ProjectionDrainPhase phase, CancellationToken ct)
    {
        if (operationId == Guid.Empty || claim < 1 || !ReferenceEquals(db, sp.GetRequiredService<ProjectionEpochRuntime>().Context))
            throw new InvalidOperationException("Readonly drain authentication requires the actual scoped ROOT context and current claim.");
        var op = await Operation(db, operationId, ct); var participants = Participants(op, sp);
        var initial = await db.Set<ProjectionFenceDrainEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operationId && x.Phase == ProjectionDrainPhase.Initial, ct);
        var gates = new List<ProjectionFencedSource>();
        foreach (var participant in participants)
        {
            ct.ThrowIfCancellationRequested();
            var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == op.TenantId && x.Owner == participant.Owner, ct);
            if (gate is null || gate.OperationId != operationId || gate.StandbyGeneration != op.NewGeneration || gate.GreatestClaim < initial.CreationClaim ||
                !gate.Fenced || gate.GateToken == Guid.Empty || gate.DrainedThrough < 0)
                throw new InvalidOperationException("Readonly source loans require nonregressing own publisher claims and the exact retained source fence token.");
            gates.Add(new(participant.Owner, participant.ManifestHash, gate.GateToken));
        }
        var sources = ClosedSources(sp); var sourceDigest = Digest(sources.Select(x => new
            { x.Owner, ContractName = x.Type.FullName, AssemblyName = x.Type.Assembly.GetName().Name }).ToArray());
        ValidateSaved(initial, op, Digest(participants), sourceDigest, JsonSerializer.Serialize(gates), Digest(gates), claim);
        if (await db.Set<ProjectionModuleEpoch>().AsNoTracking().AnyAsync(x => x.TenantId == op.TenantId && x.OperationId == op.Id && x.DrainedThrough < initial.LogHead, ct))
            throw new InvalidOperationException("Original all-source drain evidence exceeds actual retained source coverage.");
        if (phase == ProjectionDrainPhase.Initial) return initial;
        if (!op.Published || await sp.GetRequiredService<ProjectionEpochRuntime>().CurrentGenerationAsync(op.TenantId, ct) != op.NewGeneration)
            throw new InvalidOperationException("Readonly final evidence requires the actual published single tenant pointer.");
        var final = await db.Set<ProjectionFenceDrainEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operationId && x.Phase == ProjectionDrainPhase.Final, ct);
        ValidateSaved(final, op, Digest(participants), sourceDigest, JsonSerializer.Serialize(gates), Digest(gates), claim);
        if (final.LogHead < initial.LogHead || await db.Set<ProjectionModuleEpoch>().AsNoTracking().AnyAsync(x =>
            x.TenantId == op.TenantId && x.OperationId == op.Id && (x.GreatestClaim < final.CreationClaim || x.DrainedThrough != final.LogHead), ct))
            throw new InvalidOperationException("Fixed final evidence requires nonregressing own source claims and a head after initial drainage.");
        // Borrower current-claim equality is authenticated by the consumer coordinator. Loaning this immutable
        // source proof does not transfer/rewrite publisher claims to the borrower's independent claim number.
        return final;
    }

    public async Task<ProjectionFenceDrainResult> FenceAllAndDrainAsync(Guid operationId, long claim, CancellationToken ct = default,
        ProjectionRebuildWorkerLease? lease = null)
    {
        if (operationId == Guid.Empty || claim < 1) throw new InvalidOperationException("Invalid actual fence/drain operation claim.");
        // FIRST commit all actual participant source writer gates. No payload/head/drain/export is inspected before this barrier.
        await using (var fenceScope = scopes.CreateAsyncScope())
        {
            var sp = fenceScope.ServiceProvider;
            var db = sp.GetRequiredService<OberstoneDbContext>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
            SameContext(db, runtime);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            var op = await Operation(db, operationId, ct);
            if (op.Published) throw new InvalidOperationException("Initial drain cannot recapture a published operation.");
            var participants = Participants(op, sp);
            foreach (var participant in participants)
                if (lease is null) await runtime.FenceAsync(operationId, participant.Owner, claim, ct);
                else await runtime.GuardedFenceAsync(operationId, participant.Owner, claim, lease, ct);
            await HeldGates(db, runtime, op, participants, claim, ct);
            await AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            await tx.CommitAsync(ct);
        }
        return await Capture(operationId, claim, ProjectionDrainPhase.Initial, ct, lease);
    }

    public async Task<ProjectionFenceDrainResult> CaptureFinalHeadAsync(Guid operationId, long claim, CancellationToken ct = default,
        ProjectionRebuildWorkerLease? lease = null) => await Capture(operationId, claim, ProjectionDrainPhase.Final, ct, lease);

    private async Task<ProjectionFenceDrainResult> Capture(Guid operationId, long claim, ProjectionDrainPhase phase, CancellationToken ct,
        ProjectionRebuildWorkerLease? lease)
    {
        if (operationId == Guid.Empty || claim < 1) throw new InvalidOperationException("Invalid actual drain operation claim.");
        await using var scope = scopes.CreateAsyncScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OberstoneDbContext>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
        SameContext(db, runtime);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
        var op = await Operation(db, operationId, ct); var participants = Participants(op, sp);
        if (phase == ProjectionDrainPhase.Initial && op.Published) throw new InvalidOperationException("Initial drainage precedes epoch publication.");
        if (phase == ProjectionDrainPhase.Final)
        {
            if (!op.Published || await runtime.CurrentGenerationAsync(op.TenantId, ct) != op.NewGeneration)
                throw new InvalidOperationException("Final head requires the actual published single tenant visibility pointer.");
            if (!await db.Set<ProjectionFenceDrainEvidence>().AnyAsync(x => x.OperationId == operationId && x.Phase == ProjectionDrainPhase.Initial, ct))
                throw new InvalidOperationException("Final capture requires durable initial all-source drain evidence.");
        }
        var gates = await HeldGates(db, runtime, op, participants, claim, ct);
        var gateJson = JsonSerializer.Serialize(gates); var gateDigest = Digest(gates);
        var sources = ClosedSources(sp); var sourceDigest = Digest(sources.Select(x => new
            { x.Owner, ContractName = x.Type.FullName, AssemblyName = x.Type.Assembly.GetName().Name }).ToArray());
        var participantDigest = Digest(participants);
        var saved = await db.Set<ProjectionFenceDrainEvidence>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == operationId && x.Phase == phase, ct);
        if (phase == ProjectionDrainPhase.Final)
        {
            var initial = await db.Set<ProjectionFenceDrainEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operationId && x.Phase == ProjectionDrainPhase.Initial, ct);
            ValidateSaved(initial, op, participantDigest, sourceDigest, gateJson, gateDigest, claim);
        }
        var pending = await ScanUnpublished(db, sp.GetRequiredService<IEventSerializer>(), sources, op.TenantId, ct);
        if (pending.Pending > 0)
        {
            await AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            await tx.CommitAsync(ct);
            return new(ProjectionFenceDrainState.WaitingOutbox, null, pending.Scanned, pending.Pending, "WaitingOutbox");
        }
        if (saved is not null)
        {
            ValidateSaved(saved, op, participantDigest, sourceDigest, gateJson, gateDigest, claim);
            // Greatest claim may advance, but the token/manifest/head evidence is immutable. Do NOT recapture
            // a newer unrelated head or rewrite drained-through on restart/claim takeover.
            if (phase == ProjectionDrainPhase.Initial && await db.Set<ProjectionModuleEpoch>().AnyAsync(x =>
                x.TenantId == op.TenantId && x.OperationId == op.Id && x.DrainedThrough < saved.LogHead, ct))
                throw new InvalidOperationException("Durable actual owner drains diverged from their immutable initial evidence.");
            if (phase == ProjectionDrainPhase.Final && await db.Set<ProjectionModuleEpoch>().AsNoTracking().AnyAsync(x =>
                x.TenantId == op.TenantId && x.OperationId == op.Id && x.DrainedThrough != saved.LogHead, ct))
                throw new InvalidOperationException("Every actual final source drain must retain the immutable fixed final head.");
            await AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            await tx.CommitAsync(ct); return new(ProjectionFenceDrainState.Drained, saved, pending.Scanned, 0);
        }
        var head = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
        var position = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1).Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;
        if (head < 0 || head != position) throw new InvalidOperationException("Actual committed event log head/position diverged.");
        var evidence = new ProjectionFenceDrainEvidence { OperationId = op.Id, Phase = phase, TenantId = op.TenantId,
            NewGeneration = op.NewGeneration, ParticipantManifestDigest = participantDigest, SourceManifestDigest = sourceDigest,
            GatesJson = gateJson, GatesDigest = gateDigest, LogHead = head, CreationClaim = claim, RecordedUtcTicks = DateTime.UtcNow.Ticks };
        evidence.BindingDigest = HeaderDigest(evidence); db.Add(evidence);
        await db.SaveChangesAsync(ct); // Durable evidence staged FIRST in the same actual-root transaction.
        var frozen = sp.GetRequiredService<FrozenExportCoordinator>();
        foreach (var gate in gates)
        {
            var actualHead = lease is null ? await frozen.DrainAsync(op.Id, gate.Owner, claim, gate.GateToken, op.TenantId, ct) :
                await frozen.GuardedDrainAsync(op.Id, gate.Owner, claim, gate.GateToken, op.TenantId, lease, ct);
            if (actualHead != head) throw new InvalidOperationException("Actual owner source-publication drain head changed inside the all-source transaction.");
        }
        // Initial and final captures both record GENUINE source publication coverage for every owner.
        // This is not consumer replay progress; retries never recapture a newer head or rewrite initial H0.
        await AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
        await tx.CommitAsync(ct); return new(ProjectionFenceDrainState.Drained, evidence, pending.Scanned, 0);
    }

    private static async Task<(int Scanned, int Pending)> ScanUnpublished(OberstoneDbContext db, IEventSerializer serializer,
        Source[] sources, Guid tenant, CancellationToken ct)
    {
        var query = db.Set<OutboxMessage>().AsNoTracking().Where(x => !x.IsPublished || x.LeaseOwner != null || x.LeaseExpiresAt != null); // Includes leased, in-flight, retry, poison and inconsistent published-with-lease rows.
        var metadata = await query.OrderBy(x => x.Id).Select(x => new { x.Id, x.TypeName, x.EventName, x.EventVersion,
            Bytes = x.Payload.Length }).Take(MaximumRows + 1).ToArrayAsync(ct);
        if (metadata.Length > MaximumRows) throw new InvalidOperationException("DrainScanLimitExceeded");
        var byName = sources.SelectMany(x => new[] { x.Type.FullName!, x.Type.AssemblyQualifiedName!, x.Type.FullName + ", " + x.Type.Assembly.GetName().Name }
            .Distinct().Select(name => (name, x.Type))).ToDictionary(x => x.name, x => x.Type, StringComparer.Ordinal);
        var pending = 0;
        foreach (var row in metadata)
        {
            ct.ThrowIfCancellationRequested();
            if (row.Bytes is < 1 or > MaximumPayloadBytes) throw new InvalidOperationException("OutboxPayloadBoundExceeded");
            // Load only ONE metadata-validated payload. Unknown scope/poison never becomes a zero count.
            var payload = await query.Where(x => x.Id == row.Id).Select(x => x.Payload).SingleAsync(ct);
            using var doc = Decode(payload);
            var eventTenant = Scope(doc.RootElement, "TenantId"); var eventId = Scope(doc.RootElement, "EventId");
            if (eventId != row.Id) throw new InvalidOperationException("OutboxSourceIdentityMismatch");
            if (eventTenant != tenant) continue;
            if (string.IsNullOrWhiteSpace(row.EventName) || string.IsNullOrWhiteSpace(row.TypeName) || row.EventVersion < 1 || !byName.TryGetValue(row.TypeName, out var type))
                throw new InvalidOperationException("UnknownRelevantSourceContract");
            // The actual package decoder is closed over exporter-owned whitelist types only, never Type.GetType.
            var actual = Deserialize.MakeGenericMethod(type).Invoke(serializer, [payload]) as IIntegrationEvent;
            if (actual is null || actual.EventId != row.Id) throw new InvalidOperationException("InvalidActualPublisherEnvelope");
            pending++;
        }
        return (metadata.Length, pending);
    }
    private sealed record Source(string Owner, Type Type);
    private static Source[] ClosedSources(IServiceProvider services)
    {
        var masters = services.GetServices<IFrozenReferenceExporter>().ToArray();
        var derived = services.GetServices<IFrozenDerivedReferenceExporter>().ToArray();
        var registry = services.GetRequiredService<FrozenContractRegistry>();
        if (!masters.Select(x => x.Owner).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(SetupComposition.Owners.OrderBy(x => x, StringComparer.Ordinal)))
            throw new InvalidOperationException("Every approved independent source owner requires exactly one real exporter registration.");
        var all = masters.Concat(derived).ToArray();
        if (all.Any(x => !SetupComposition.Owners.Contains(x.Owner) || x.ContractTypes.Count == 0 || x.ContractTypes.Any(t =>
            !registry.Contains(t) || !typeof(IIntegrationEvent).IsAssignableFrom(t) || t.ContainsGenericParameters ||
            t.Assembly.GetName().Name != x.Owner + ".Contracts" || t.FullName is null)))
            throw new InvalidOperationException("Only actual closed exporter publisher-assembly contracts can certify source drainage.");
        return all.SelectMany(x => x.ContractTypes.Select(t => new Source(x.Owner, t))).Distinct()
            .OrderBy(x => x.Owner, StringComparer.Ordinal).ThenBy(x => x.Type.FullName, StringComparer.Ordinal).ToArray();
    }
    private static string ConsumerDigest(IServiceProvider services, string owner, ProjectionHandlerRegistration[] all)
    {
        var registry = services.GetRequiredService<IProjectionHandlerRegistry>();
        var roles = all.Where(x => x.Owner == owner && x.Role == RebuildHandlerRole.Projection).ToArray();
        if (roles.Any(x => registry.Find(x.HandlerType, x.EventType) != x || x.HandlerType.Assembly.GetName().Name != owner ||
            !typeof(IIntegrationEvent).IsAssignableFrom(x.EventType) || x.HandlerType.ContainsGenericParameters || x.EventType.ContainsGenericParameters))
            throw new InvalidOperationException("Only exact closed actual owner projection roles can bind source participants.");
        // Same canonical identity as actual replay; no dependency on a not-yet-built optional dataset helper.
        return Digest(roles.OrderBy(x => x.HandlerType.FullName, StringComparer.Ordinal).ThenBy(x => x.EventType.FullName, StringComparer.Ordinal)
            .Select(x => new { x.Owner, Handler = x.HandlerType.FullName, Event = x.EventType.FullName, Serialization = x.EventType.AssemblyQualifiedName, x.Role }).ToArray());
    }
    private static string PublisherDigest(string owner, Source[] sources)
    {
        var owned = sources.Where(x => x.Owner == owner).Select(x => x.Type.FullName).ToArray();
        if (owned.Length == 0) throw new InvalidOperationException("Source-only owner has no genuine publisher contracts.");
        return Digest(new { Owner = owner, SourceContracts = owned });
    }
    private static ProjectionParticipant[] Participants(ProjectionEpochOperation op, IServiceProvider sp)
    {
        var participants = JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson) ?? throw new InvalidOperationException("Invalid durable participants.");
        foreach (var participant in participants) participant.Validate();
        var required = RequiredParticipants(sp);
        if (!participants.OrderBy(x => x.Owner, StringComparer.Ordinal).SequenceEqual(required))
            throw new InvalidOperationException("The durable operation must bind ALL twelve actual closed source/consumer participants.");
        return participants.OrderBy(x => x.Owner, StringComparer.Ordinal).ToArray();
    }
    private static async Task<ProjectionFencedSource[]> HeldGates(OberstoneDbContext db, ProjectionEpochRuntime runtime,
        ProjectionEpochOperation op, ProjectionParticipant[] participants, long claim, CancellationToken ct)
    {
        var result = new List<ProjectionFencedSource>();
        foreach (var participant in participants)
        {
            // Serialize against real source write/current-effect gates and claim takeover. Never accept a passed token list.
            var query = db.Set<ProjectionModuleEpoch>().Where(x => x.TenantId == op.TenantId && x.Owner == participant.Owner);
            await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Version, x => x.Version), ct);
            var gate = await query.AsNoTracking().SingleOrDefaultAsync(ct);
            if (gate is null || gate.OperationId != op.Id || gate.StandbyGeneration != op.NewGeneration ||
                gate.GreatestClaim != claim || !gate.Fenced || gate.GateToken == Guid.Empty)
                throw new InvalidOperationException("Every actual participant must hold the exact latest-claim source writer fence.");
            result.Add(new(participant.Owner, participant.ManifestHash, gate.GateToken));
        }
        return result.ToArray();
    }
    private static async Task<ProjectionEpochOperation> Operation(OberstoneDbContext db, Guid id, CancellationToken ct)
    {
        var op = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == id, ct);
        if (op.TenantId == Guid.Empty || op.NewGeneration == Guid.Empty || op.NewGeneration == ProjectionGenerations.Legacy)
            throw new InvalidOperationException("Invalid durable tenant/generation operation.");
        return op;
    }
    internal static async Task AssertWorkerLeaseAsync(OberstoneDbContext db, IServiceProvider sp, Guid operationId,
        long claim, ProjectionRebuildWorkerLease? lease, CancellationToken ct)
    {
        var enrolled = db.Model.FindEntityType(typeof(ProjectionRebuildBridgeState)) is not null &&
            await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().AnyAsync(x => x.OperationId == operationId && x.ProtocolVersion == 2, ct);
        if (lease is null)
        {
            if (enrolled) throw new InvalidOperationException("RebuildWorkerLeaseRequired");
            return; // Backward-compatible actual primitives for operations NOT enrolled in protocol V2.
        }
        if (lease.OperationId != operationId || lease.ClaimNumber != claim)
            throw new InvalidOperationException("RebuildWorkerLeasePrimitiveIdentityMismatch");
        await sp.GetRequiredService<IProjectionRebuildLeaseGuard>().AssertAsync(db, lease, ct);
        // Core admission is bound privately to this ACTUAL DbContext + transaction identity. A standalone
        // guard assertion is NOT permission for Runtime.LockClaim/Frozen.Drain on an enrolled operation.
        await ProjectionEffectLease.AssertAsync(db, operationId, lease, ct);
        var epoch = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == operationId, ct);
        if (epoch.TenantId != lease.TenantId || epoch.NewGeneration != lease.NewGeneration)
            throw new InvalidOperationException("RebuildWorkerLeaseEpochBindingMismatch");
    }
    private static void SameContext(OberstoneDbContext db, ProjectionEpochRuntime runtime)
    { if (!ReferenceEquals(db, runtime.Context) || db.Database.CurrentTransaction is not null) throw new InvalidOperationException("A fresh independent actual-root scope is required."); }
    private static string Digest<T>(T value) => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(value));
    private static string HeaderDigest(ProjectionFenceDrainEvidence x) => Digest(new { x.OperationId, x.Phase, x.TenantId,
        x.NewGeneration, x.ParticipantManifestDigest, x.SourceManifestDigest, x.GatesJson, x.GatesDigest, x.LogHead, x.CreationClaim, x.RecordedUtcTicks });
    private static void ValidateSaved(ProjectionFenceDrainEvidence saved, ProjectionEpochOperation op, string participants,
        string sources, string gates, string gateDigest, long claim)
    {
        if (saved.TenantId != op.TenantId || saved.NewGeneration != op.NewGeneration || saved.ParticipantManifestDigest != participants ||
            saved.SourceManifestDigest != sources || saved.GatesJson != gates || saved.GatesDigest != gateDigest || saved.LogHead < 0 ||
            saved.CreationClaim < 1 || saved.CreationClaim > claim || saved.BindingDigest != HeaderDigest(saved))
            throw new InvalidOperationException("Immutable all-source drain evidence is stale, altered or conflicting.");
    }
    private static JsonDocument Decode(byte[] payload)
    {
        using var input = new MemoryStream(payload, false); using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(); var buffer = new byte[8192]; int bytes;
        while ((bytes = gzip.Read(buffer)) != 0) { if (output.Length + bytes > MaximumPayloadBytes) throw new InvalidOperationException("OutboxExpandedPayloadBoundExceeded"); output.Write(buffer, 0, bytes); }
        return JsonDocument.Parse(output.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
    }
    private static Guid Scope(JsonElement json, string name)
    {
        if (json.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("InvalidOutboxScope");
        var fields = json.EnumerateObject().Where(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (fields.Length != 1 || fields[0].Value.ValueKind != JsonValueKind.String || !fields[0].Value.TryGetGuid(out var value) || value == Guid.Empty)
            throw new InvalidOperationException("MissingOrAmbiguousOutboxScope");
        return value;
    }
}
