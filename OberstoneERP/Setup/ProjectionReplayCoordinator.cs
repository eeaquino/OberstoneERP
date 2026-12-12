using System.Data;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public enum ProjectionReplayPhase { Log, AuthoritativeFacts, DerivedFacts }
public sealed record ProjectionLogBatchRequest(Guid OperationId, string Owner, Guid TenantId,
    Guid GenerationId, long ClaimNumber, long DatasetLogHead, long StartAfter = 0, int BatchSize = 100, ProjectionRebuildWorkerLease? Lease = null);
public sealed record ProjectionFrozenBatchRequest(Guid OperationId, string Owner, Guid TenantId,
    Guid GenerationId, long ClaimNumber, Guid ExportId, ProjectionImportKind Kind, int BatchSize = 100, ProjectionRebuildWorkerLease? Lease = null);
public sealed record ProjectionFinalLogBatchRequest(Guid FinalDatasetId, string Owner, ProjectionRebuildWorkerLease Lease, int BatchSize = 100);
public sealed record ProjectionReplayBatchResult(long Cursor, long Scanned, long DeliveredEvents,
    long AppliedEffects, long AppliedGlobalThrough, long HighWatermark, bool HasMore, string ProofDigest);

/// <summary>Infrastructure-owned cursor only. Original transport consumer offsets are never reset or written.</summary>
public sealed class ProjectionReplayProgress
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid TenantId { get; set; }
    public string Owner { get; set; } = "";
    public Guid GenerationId { get; set; }
    public ProjectionReplayPhase Phase { get; set; }
    public Guid ExportId { get; set; }
    public long DatasetHead { get; set; }
    public long StartAfter { get; set; }
    public long Cursor { get; set; }
    public long Scanned { get; set; }
    public long DeliveredEvents { get; set; }
    public long AppliedEffects { get; set; }
    public long GreatestClaim { get; set; }
    public long Version { get; set; } = 1;
    public string DatasetDigest { get; set; } = "";
    public string HandlerManifestDigest { get; set; } = "";
    public string ProofDigest { get; set; } = "";
}
public static class ProjectionReplayModel
{
    public static ModelBuilder AddProjectionReplayEntities(this ModelBuilder model)
    {
        model.Entity<ProjectionReplayProgress>(b =>
        {
            b.ToTable("__Setup_ProjectionReplayProgress"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Owner).HasMaxLength(120); b.Property(x => x.DatasetDigest).HasMaxLength(64);
            b.Property(x => x.HandlerManifestDigest).HasMaxLength(64); b.Property(x => x.ProofDigest).HasMaxLength(64); b.Property(x => x.Version).IsConcurrencyToken();
            b.HasIndex(x => new { x.OperationId, x.Owner, x.GenerationId, x.Phase, x.DatasetDigest }).IsUnique();
        });
        return model;
    }
}

/// <summary>
/// Bounded real projection dispatch. A fresh independent scope and Serializable owner transaction
/// commit pure effects, generation receipts and this cursor together. Not a verify/cutover/release proof.
/// </summary>
public sealed class ProjectionReplayCoordinator(IServiceScopeFactory scopeFactory)
{
    public const int MaximumPayloadBytes = 1024 * 1024;
    private static readonly MethodInfo Deserialize = typeof(IEventSerializer).GetMethods().Single(x => x.Name == "DeserializePayload" && x.IsGenericMethodDefinition);

    public Task<ProjectionReplayBatchResult> ReplayLogBatchAsync(ProjectionLogBatchRequest request, CancellationToken ct = default) => ReplayLogCore(request, null, ct);
    public Task<ProjectionReplayBatchResult> ReplayFinalLogBatchAsync(ProjectionFinalLogBatchRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request.Lease);
        if (request.FinalDatasetId == Guid.Empty) throw new InvalidOperationException("Missing sealed final dataset.");
        return ReplayLogCore(new(request.Lease.OperationId, request.Owner, request.Lease.TenantId, request.Lease.NewGeneration,
            request.Lease.ClaimNumber, 0, BatchSize: request.BatchSize, Lease: request.Lease), request.FinalDatasetId, ct);
    }
    private async Task<ProjectionReplayBatchResult> ReplayLogCore(ProjectionLogBatchRequest request, Guid? finalDataset, CancellationToken ct)
    {
        Validate(request.OperationId, request.Owner, request.TenantId, request.GenerationId, request.ClaimNumber, request.BatchSize);
        if (request.StartAfter < 0 || request.DatasetLogHead < request.StartAfter) throw new InvalidOperationException("Invalid immutable log replay range.");
        await using var scope = scopeFactory.CreateAsyncScope();
        var sp = scope.ServiceProvider; var db = sp.GetRequiredService<OberstoneDbContext>();
        var runtime = sp.GetRequiredService<ProjectionEpochRuntime>(); var serializer = sp.GetRequiredService<IEventSerializer>();
        var roles = Roles(sp, request.Owner);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            ProjectionEffectLease.Binding(request.Lease, request.OperationId, request.TenantId, request.GenerationId, request.ClaimNumber);
            await ProjectionEffectLease.AssertAsync(db, request.OperationId, request.Lease, ct);
            if (finalDataset is Guid finalId)
            {
                var dataset = await sp.GetRequiredService<ProjectionDatasetCoordinator>().ReadFinalDatasetAsync(finalId, request.Owner, request.Lease!, ct);
                request = request with { DatasetLogHead = dataset.Binding.Head, StartAfter = dataset.FrozenHead };
            }
            else await ValidateClaim(runtime, request.OperationId, request.Owner, request.TenantId, request.GenerationId, request.ClaimNumber, ct);
            var head = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
            if (request.DatasetLogHead > head) throw new InvalidOperationException("The requested log watermark has not been durably published.");
            var digest = Digest(new { request.DatasetLogHead, request.StartAfter });
            var state = await Progress(db, request.OperationId, request.Owner, request.TenantId, request.GenerationId,
                request.ClaimNumber, ProjectionReplayPhase.Log, Guid.Empty, request.DatasetLogHead, request.StartAfter, digest, ManifestDigest(roles), ct);
            var metadata = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber > state.Cursor && x.SequenceNumber <= state.DatasetHead)
                .OrderBy(x => x.SequenceNumber).Select(x => new { x.SequenceNumber, x.EventId, x.TypeName, Bytes = x.Payload.Length })
                .Take(request.BatchSize + 1).ToArrayAsync(ct);
            foreach (var row in metadata.Take(request.BatchSize))
            {
                if (row.SequenceNumber != state.Cursor + 1) throw new InvalidOperationException("The immutable log contains a gap; no replay watermark can be certified.");
                var subscribed = roles.Where(x => x.EventType.FullName == row.TypeName || x.EventType.AssemblyQualifiedName == row.TypeName).ToArray();
                var effects = 0L; var delivered = false; var disposition = "unsubscribed";
                if (subscribed.Length != 0)
                {
                    if (row.Bytes is < 1 or > MaximumPayloadBytes) throw new InvalidOperationException("A potentially relevant log envelope exceeds the compressed payload bound.");
                    var bytes = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber == row.SequenceNumber).Select(x => x.Payload).SingleAsync(ct);
                    using var json = Decode(bytes);
                    var tenant = GuidField(json.RootElement, "TenantId"); var company = GuidField(json.RootElement, "CompanyId", true);
                    if (GuidField(json.RootElement, "EventId") != row.EventId) throw new InvalidOperationException("Log metadata/payload event identity differs.");
                    if (tenant == request.TenantId)
                    {
                        var type = subscribed[0].EventType;
                        if (subscribed.Any(x => x.EventType != type)) throw new InvalidOperationException("Ambiguous closed serialization type.");
                        var message = DecodeContract(serializer, type, bytes);
                        ValidateMessage(message, tenant, company, row.EventId);
                        var gateToken = finalDataset is null ? Guid.Empty : await db.Set<ProjectionModuleEpoch>().Where(x => x.TenantId == request.TenantId && x.Owner == request.Owner).Select(x => x.GateToken).SingleAsync(ct);
                        using var execution = finalDataset is null
                            ? await runtime.EnterStandbyAsync(request.OperationId, request.Owner, company, request.ClaimNumber, ct)
                            : await runtime.EnterPostPublicationCatchUpAsync(request.OperationId, request.Owner, company, request.ClaimNumber, gateToken, ct);
                        effects = await Deliver(sp, db, subscribed, message, tenant, company, request.GenerationId, ct);
                        delivered = true; disposition = "projection";
                    }
                    else disposition = "other-tenant";
                }
                state.Cursor = row.SequenceNumber; state.Scanned++;
                if (delivered) state.DeliveredEvents++;
                state.AppliedEffects += effects; state.Version++;
                state.ProofDigest = Digest(new { Previous = state.ProofDigest, row.SequenceNumber, row.EventId, row.TypeName, disposition, effects });
                await db.SaveChangesAsync(ct); // Keep root metadata unchanged before the next owner store enforcement.
            }
            if (metadata.Length == 0 && state.Cursor < state.DatasetHead) throw new InvalidOperationException("The declared immutable log range is incomplete.");
            await ProjectionEffectLease.AssertAsync(db, request.OperationId, request.Lease, ct);
            await tx.CommitAsync(ct);
            return Result(state, state.Cursor < state.DatasetHead);
        }
        catch { await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); throw; }
    }

    public async Task<ProjectionReplayBatchResult> DispatchFrozenBatchAsync(ProjectionFrozenBatchRequest request, CancellationToken ct = default)
    {
        Validate(request.OperationId, request.Owner, request.TenantId, request.GenerationId, request.ClaimNumber, request.BatchSize);
        if (request.ExportId == Guid.Empty || !Enum.IsDefined(request.Kind)) throw new InvalidOperationException("Invalid frozen replay binding.");
        await using var scope = scopeFactory.CreateAsyncScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OberstoneDbContext>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
        var serializer = sp.GetRequiredService<IEventSerializer>(); var coordinator = sp.GetRequiredService<FrozenExportCoordinator>();
        var roles = Roles(sp, request.Owner);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            ProjectionEffectLease.Binding(request.Lease, request.OperationId, request.TenantId, request.GenerationId, request.ClaimNumber);
            await ProjectionEffectLease.AssertAsync(db, request.OperationId, request.Lease, ct);
            await ValidateClaim(runtime, request.OperationId, request.Owner, request.TenantId, request.GenerationId, request.ClaimNumber, ct);
            var export = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == request.ExportId, ct);
            if (!export.Sealed || export.OperationId != request.OperationId || export.TenantId != request.TenantId ||
                export.GenerationId != request.GenerationId || export.Kind != request.Kind || export.FactCount is < 0 or > 100000)
                throw new InvalidOperationException("Frozen dataset is outside this operation/tenant/epoch/kind.");
            // Terminal chunk access authenticates the immutable header even for a genuinely empty
            // snapshot. A caller-supplied empty/sealed flag is not sufficient evidence.
            await coordinator.ReadChunkAsync(request.ExportId, request.TenantId, export.Owner, export.ChunkCount, ct);
            var phase = request.Kind == ProjectionImportKind.AuthoritativeFrozen ? ProjectionReplayPhase.AuthoritativeFacts : ProjectionReplayPhase.DerivedFacts;
            var digest = Digest(new { request.ExportId, export.Digest, export.BindingDigest, export.Kind, export.SourceHead, export.FactCount });
            var state = await Progress(db, request.OperationId, request.Owner, request.TenantId, request.GenerationId, request.ClaimNumber,
                phase, request.ExportId, export.FactCount, 0, digest, ManifestDigest(roles), ct);
            var metadata = await db.Set<FrozenExportFact>().AsNoTracking().Where(x => x.ExportId == request.ExportId && x.Ordinal >= state.Cursor)
                .OrderBy(x => x.Ordinal).Select(x => new { x.Ordinal, x.ChunkNumber, x.ContractName }).Take(request.BatchSize + 1).ToArrayAsync(ct);
            FrozenChunkResult? chunk = null;
            foreach (var row in metadata.Take(request.BatchSize))
            {
                if (row.Ordinal != state.Cursor) throw new InvalidOperationException("Frozen fact ordinal gap.");
                if (chunk is null || chunk.Number != row.ChunkNumber) chunk = await coordinator.ReadChunkAsync(request.ExportId, request.TenantId, export.Owner, row.ChunkNumber, ct);
                var saved = chunk.Facts.Single(x => x.Ordinal == row.Ordinal);
                var subscribed = roles.Where(x => x.EventType.FullName == saved.ContractName).ToArray();
                long effects = 0;
                if (subscribed.Length != 0)
                {
                    // The coordinator authenticates the sealed source and its exact fact before a handler is invoked.
                    using var execution = request.Kind == ProjectionImportKind.AuthoritativeFrozen
                        ? await coordinator.EnterAuthoritativeImportAsync(request.OperationId, request.Owner, request.ClaimNumber, request.ExportId, row.Ordinal, ct)
                        : await coordinator.EnterDerivedImportAsync(request.OperationId, request.Owner, request.ClaimNumber, request.ExportId, row.Ordinal, ct);
                    var message = DecodeContract(serializer, subscribed[0].EventType, saved.Payload);
                    ValidateMessage(message, saved.TenantId, saved.CompanyId, saved.EventId);
                    effects = await Deliver(sp, db, subscribed, message, saved.TenantId, saved.CompanyId, request.GenerationId, ct);
                    state.DeliveredEvents++;
                }
                state.Cursor++; state.Scanned++; state.AppliedEffects += effects; state.Version++;
                state.ProofDigest = Digest(new { Previous = state.ProofDigest, row.Ordinal, saved.EventId, saved.Digest, effects });
                await db.SaveChangesAsync(ct);
            }
            if (metadata.Length == 0 && state.Cursor < export.FactCount) throw new InvalidOperationException("Frozen dataset is incomplete.");
            await ProjectionEffectLease.AssertAsync(db, request.OperationId, request.Lease, ct);
            await tx.CommitAsync(ct); return Result(state, state.Cursor < export.FactCount);
        }
        catch { await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); throw; }
    }

    /// <summary>Exact readonly manifest identity shared with sealed dataset/progress evidence; no role inference.</summary>
    public static string ClosedConsumerManifestDigest(IServiceProvider sp, string owner) => ManifestDigest(Roles(sp, owner));
    private static ProjectionHandlerRegistration[] Roles(IServiceProvider sp, string owner)
    {
        var registry = sp.GetRequiredService<IProjectionHandlerRegistry>();
        var entries = sp.GetServices<ProjectionHandlerRegistration>().Distinct().Where(x => x.Owner == owner && x.Role == RebuildHandlerRole.Projection).ToArray();
        if (entries.Length == 0) throw new InvalidOperationException("MissingProjectionReplayHandlers (source-only owners do not invent projection handlers).");
        foreach (var entry in entries)
            if (registry.Find(entry.HandlerType, entry.EventType) != entry || entry.HandlerType.Assembly.GetName().Name != owner ||
                !typeof(IIntegrationEvent).IsAssignableFrom(entry.EventType) || entry.EventType.ContainsGenericParameters || entry.HandlerType.ContainsGenericParameters)
                throw new InvalidOperationException("Replay role is not an exact closed owner projection registration.");
        return entries;
    }
    private static async Task ValidateClaim(ProjectionEpochRuntime runtime, Guid operation, string owner, Guid tenant, Guid generation, long claim, CancellationToken ct)
    {
        using var trusted = await runtime.EnterStandbyAsync(operation, owner, Guid.Empty, claim, ct);
        if (runtime.Current!.TenantId != tenant || runtime.Current.GenerationId != generation) throw new InvalidOperationException("Replay tenant/generation differs from the durable operation.");
        await runtime.GuardWriteAsync(owner, tenant, ct); // Actual owner gate lock lasts until this independent batch transaction commits.
    }
    private static async Task<long> Deliver(IServiceProvider sp, OberstoneDbContext db, ProjectionHandlerRegistration[] roles,
        IIntegrationEvent message, Guid tenant, Guid company, Guid generation, CancellationToken ct)
    {
        long applied = 0;
        foreach (var role in roles)
        {
            var effect = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(role.HandlerType.FullName!)));
            var before = await db.Set<ProjectionGenerationReceipt>().AsNoTracking().AnyAsync(x => x.Consumer == role.Owner && x.Effect == effect &&
                x.EventId == message.EventId && x.TenantId == tenant && x.CompanyId == company && x.GenerationId == generation, ct);
            var wrapper = typeof(ReliableHandler<,>).MakeGenericType(role.EventType, role.HandlerType);
            var instance = ActivatorUtilities.CreateInstance(sp, wrapper);
            var method = wrapper.GetMethod("HandleAsync")!;
            try { await (Task)method.Invoke(instance, [message, ct])!; }
            catch (TargetInvocationException ex) when (ex.InnerException is not null) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw(); throw; }
            var after = await db.Set<ProjectionGenerationReceipt>().AsNoTracking().AnyAsync(x => x.Consumer == role.Owner && x.Effect == effect &&
                x.EventId == message.EventId && x.TenantId == tenant && x.CompanyId == company && x.GenerationId == generation, ct);
            if (!after) throw new InvalidOperationException("Projection handler returned without its atomic generation receipt.");
            if (!before) applied++;
        }
        return applied;
    }
    private static async Task<ProjectionReplayProgress> Progress(OberstoneDbContext db, Guid operation, string owner, Guid tenant, Guid generation,
        long claim, ProjectionReplayPhase phase, Guid export, long head, long start, string dataset, string manifest, CancellationToken ct)
    {
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { operation, owner, generation, phase, dataset })).AsSpan(0, 16));
        var row = await db.Set<ProjectionReplayProgress>().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null)
        {
            row = new() { Id = id, OperationId = operation, Owner = owner, TenantId = tenant, GenerationId = generation,
                Phase = phase, ExportId = export, DatasetHead = head, StartAfter = start, Cursor = start, DatasetDigest = dataset,
                GreatestClaim = claim, HandlerManifestDigest = manifest, ProofDigest = Digest(new { operation, owner, tenant, generation, phase, dataset, manifest }) };
            db.Add(row); await db.SaveChangesAsync(ct);
        }
        else
        {
            if (row.OperationId != operation || row.Owner != owner || row.TenantId != tenant || row.GenerationId != generation || row.Phase != phase ||
                row.ExportId != export || row.DatasetHead != head || row.StartAfter != start || row.DatasetDigest != dataset || row.HandlerManifestDigest != manifest || row.GreatestClaim > claim)
                throw new InvalidOperationException("Replay dataset/claim binding is immutable.");
            if (row.GreatestClaim != claim) { row.GreatestClaim = claim; row.Version++; await db.SaveChangesAsync(ct); }
        }
        return row;
    }
    private static ProjectionReplayBatchResult Result(ProjectionReplayProgress row, bool more) => new(row.Cursor, row.Scanned, row.DeliveredEvents,
        row.AppliedEffects, row.Phase == ProjectionReplayPhase.Log ? row.Cursor : 0, row.DatasetHead, more, row.ProofDigest);
    private static string ManifestDigest(ProjectionHandlerRegistration[] roles) => Digest(roles.OrderBy(x => x.HandlerType.FullName, StringComparer.Ordinal)
        .ThenBy(x => x.EventType.FullName, StringComparer.Ordinal).Select(x => new { x.Owner, Handler = x.HandlerType.FullName, Event = x.EventType.FullName, Serialization = x.EventType.AssemblyQualifiedName, x.Role }).ToArray());
    private static string Digest<T>(T value) => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(value));
    private static void Validate(Guid op, string owner, Guid tenant, Guid generation, long claim, int batch)
    {
        if (op == Guid.Empty || tenant == Guid.Empty || generation == Guid.Empty || generation == ProjectionGenerations.Legacy ||
            string.IsNullOrWhiteSpace(owner) || owner.Length > 120 || claim < 1 || batch is < 1 or > 1000)
            throw new InvalidOperationException("Invalid projection replay batch binding/bounds.");
    }
    private static IIntegrationEvent DecodeContract(IEventSerializer serializer, Type type, byte[] bytes) =>
        Deserialize.MakeGenericMethod(type).Invoke(serializer, [bytes]) as IIntegrationEvent ?? throw new InvalidOperationException("Invalid closed publisher event.");
    private static void ValidateMessage(IIntegrationEvent message, Guid tenant, Guid company, Guid eventId)
    {
        if (message.EventId != eventId || message.GetType().GetProperty("TenantId")?.GetValue(message) is not Guid actualTenant || actualTenant != tenant ||
            (message.GetType().GetProperty("CompanyId")?.GetValue(message) is Guid actualCompany ? actualCompany : Guid.Empty) != company)
            throw new InvalidOperationException("Decoded contract differs from envelope event identity/scope.");
    }
    private static JsonDocument Decode(byte[] bytes)
    {
        if (bytes.Length > MaximumPayloadBytes) throw new InvalidOperationException("Compressed replay payload exceeds 1 MiB.");
        using var input = new MemoryStream(bytes, false); using var gzip = new GZipStream(input, CompressionMode.Decompress); using var output = new MemoryStream();
        var buffer = new byte[8192]; int read;
        while ((read = gzip.Read(buffer)) != 0) { if (output.Length + read > MaximumPayloadBytes) throw new InvalidOperationException("Expanded replay payload exceeds 1 MiB."); output.Write(buffer, 0, read); }
        return JsonDocument.Parse(output.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
    }
    private static Guid GuidField(JsonElement value, string name, bool optional = false)
    {
        var fields = value.EnumerateObject().Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (optional && fields.Length == 0) return Guid.Empty;
        if (fields.Length != 1 || fields[0].Value.ValueKind != JsonValueKind.String || !fields[0].Value.TryGetGuid(out var id) || !optional && id == Guid.Empty)
            throw new InvalidOperationException("Replay envelope contains missing/ambiguous/invalid scope or event identity.");
        return id;
    }
}

/// <summary>Nonforgeable ROOT lease authorization tied to the actual transaction identity, never an owner/header flag.</summary>
public static class ProjectionEffectLease
{
    private sealed class Authorization { public Guid Transaction; public ProjectionRebuildWorkerLease? Lease; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DbContext, Authorization> Active = new();
    public static async Task<bool> EnrolledAsync(DbContext db, Guid operation, CancellationToken ct = default) => db.Model.FindEntityType(typeof(ProjectionRebuildBridgeState)) is not null &&
        await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().AnyAsync(x => x.OperationId == operation && x.ProtocolVersion == 2, ct);
    internal static ProjectionRebuildWorkerLease? Current(DbContext db, Guid operation) => db.Database.CurrentTransaction is { } tx && Active.TryGetValue(db, out var active) && active.Transaction == tx.TransactionId && active.Lease?.OperationId == operation ? active.Lease : null;
    internal static async Task CheckAsync(DbContext db, Guid operation, CancellationToken ct, long? claim = null)
    {
        if (db.Database.CurrentTransaction is not null || await EnrolledAsync(db, operation, ct)) await AssertAsync(db, operation, null, ct);
        if (claim is not null && db.Database.CurrentTransaction is { } tx && Active.TryGetValue(db, out var active) && active.Transaction == tx.TransactionId && active.Lease?.OperationId == operation && active.Lease.ClaimNumber != claim)
            throw new InvalidOperationException("ProjectionEffectLeaseClaimMismatch");
    }
    public static async Task AssertAsync(DbContext db, Guid operation, ProjectionRebuildWorkerLease? lease, CancellationToken ct = default)
    {
        var tx = db.Database.CurrentTransaction ?? throw new InvalidOperationException("ProjectionEffectActualTransactionRequired");
        var enrolled = db.Model.FindEntityType(typeof(ProjectionRebuildBridgeState)) is not null &&
            await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().AnyAsync(x => x.OperationId == operation && x.ProtocolVersion == 2, ct);
        if (lease is null)
        {
            if (Active.TryGetValue(db, out var previous) && previous.Transaction == tx.TransactionId && previous.Lease is not null) lease = previous.Lease;
            else if (enrolled) throw new InvalidOperationException("ProjectionEffectV2WorkerLeaseRequired");
            else return;
        }
        if (lease.OperationId != operation) throw new InvalidOperationException("ProjectionEffectLeaseOperationMismatch");
        await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db, lease, ct);
        var authorization = Active.GetValue(db, _ => new Authorization()); authorization.Transaction = tx.TransactionId; authorization.Lease = lease;
    }
    public static void Binding(ProjectionRebuildWorkerLease? lease, Guid operation, Guid tenant, Guid generation, long claim)
    {
        if (lease is not null && (lease.OperationId != operation || lease.TenantId != tenant || lease.NewGeneration != generation || lease.ClaimNumber != claim))
            throw new InvalidOperationException("ProjectionEffectLeaseDatasetBindingMismatch");
    }
}
