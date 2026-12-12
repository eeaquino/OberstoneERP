using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed class FrozenExportState
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid TenantId { get; set; }
    public string Owner { get; set; } = "";
    public Guid GenerationId { get; set; }
    public long ClaimNumber { get; set; }
    public long SourceHead { get; set; }
    public long FactCount { get; set; }
    public long ChunkCount { get; set; }
    public string Digest { get; set; } = "";
    public string BindingDigest { get; set; } = "";
    public bool Sealed { get; set; }
    public ProjectionImportKind Kind { get; set; } = ProjectionImportKind.AuthoritativeFrozen;
}
public sealed class FrozenExportChunk
{
    public Guid ExportId { get; set; }
    public long Number { get; set; }
    public long FirstOrdinal { get; set; }
    public int FactCount { get; set; }
    public int PayloadBytes { get; set; }
    public string Digest { get; set; } = "";
}
public sealed class FrozenExportFact
{
    public Guid ExportId { get; set; }
    public long Ordinal { get; set; }
    public long ChunkNumber { get; set; }
    public string ContractName { get; set; } = "";
    public string SourceKey { get; set; } = "";
    public long SourceVersion { get; set; }
    public Guid EventId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public byte[] Payload { get; set; } = [];
    public string Digest { get; set; } = "";
}
public sealed record FrozenChunkResult(FrozenExportSummary Export, long Number, long NextChunk,
    bool Complete, IReadOnlyList<FrozenExportFact> Facts, string Digest);

public static class FrozenExportModel
{
    public static ModelBuilder AddFrozenExportEntities(this ModelBuilder model)
    {
        model.Entity<FrozenExportState>(b => { b.ToTable("__Setup_FrozenExports"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever(); b.Property(x => x.Owner).HasMaxLength(120); b.Property(x => x.Digest).HasMaxLength(64); b.Property(x => x.BindingDigest).HasMaxLength(64); b.HasIndex(x => new { x.TenantId, x.Owner, x.OperationId, x.Kind }).IsUnique(); });
        model.Entity<FrozenExportChunk>(b => { b.ToTable("__Setup_FrozenExportChunks"); b.HasKey(x => new { x.ExportId, x.Number }); b.Property(x => x.Digest).HasMaxLength(64); });
        model.Entity<FrozenExportFact>(b => { b.ToTable("__Setup_FrozenExportFacts"); b.HasKey(x => new { x.ExportId, x.Ordinal }); b.Property(x => x.ContractName).HasMaxLength(512); b.Property(x => x.SourceKey).HasMaxLength(512); b.Property(x => x.Digest).HasMaxLength(64); b.HasIndex(x => new { x.ExportId, x.EventId }).IsUnique(); });
        return model;
    }
}

/// <summary>One real owner snapshot transaction, frozen immutable contract facts and bounded durable chunks.</summary>
public sealed class FrozenExportCoordinator(DbContext db, ProjectionEpochRuntime runtime, IEventSerializer serializer,
    FrozenContractRegistry contracts, IEnumerable<IFrozenReferenceExporter> exporters,
    IEnumerable<IFrozenDerivedReferenceExporter>? derivedExporters = null)
{
    public const int MaximumBytes = 1024 * 1024;
    private static readonly MethodInfo Serialize = typeof(IEventSerializer).GetMethods().Single(x => x.Name == "SerializePayload" && x.IsGenericMethodDefinition);
    private readonly IReadOnlyDictionary<string, IFrozenReferenceExporter> byOwner = exporters.ToDictionary(x => x.Owner, StringComparer.Ordinal);

    private readonly IReadOnlyDictionary<string, IFrozenDerivedReferenceExporter> derivedByOwner =
        (derivedExporters ?? []).ToDictionary(x => x.Owner, StringComparer.Ordinal);

    public Task<FrozenExportSummary> FreezeAsync(FrozenExportRequest request, CancellationToken ct = default) =>
        Freeze(request, ProjectionImportKind.AuthoritativeFrozen, ct);
    public Task<FrozenExportSummary> FreezeDerivedAsync(FrozenExportRequest request, CancellationToken ct = default) =>
        Freeze(request, ProjectionImportKind.DerivedReconciliation, ct);

    private async Task<FrozenExportSummary> Freeze(FrozenExportRequest request, ProjectionImportKind kind, CancellationToken ct)
    {
        Validate(request);
        if (!ReferenceEquals(db, runtime.Context)) throw new InvalidOperationException("Frozen export and gate must use the same scoped context.");
        IFrozenReferenceExporter exporter = kind == ProjectionImportKind.AuthoritativeFrozen
            ? byOwner.GetValueOrDefault(request.Owner) ?? throw new InvalidOperationException("MissingFrozenExporter")
            : derivedByOwner.GetValueOrDefault(request.Owner) ?? throw new InvalidOperationException("MissingDerivedFrozenExporter");
        if (exporter.ContractTypes.Count == 0 || exporter.ContractTypes.Any(t => !contracts.Contains(t) ||
            (t.Assembly.GetName().Name != request.Owner + ".Contracts" && t.Assembly.GetName().Name != request.Owner)))
            throw new InvalidOperationException("Exporter contract types must be explicit publisher-owned registrations.");
        FrozenExportSummary? result = null;
        await runtime.Mutate(async () =>
        {
            var gate = await runtime.LockClaim(request.OperationId, request.Owner, request.ClaimNumber, ct);
            if (gate.TenantId != request.TenantId || gate.StandbyGeneration != request.GenerationId)
                throw new InvalidOperationException("Frozen export generation/tenant must match the durable owner claim.");
            var existing = await db.Set<FrozenExportState>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.ExportId, ct);
            if (existing is not null)
            {
                Match(existing, request);
                if (existing.Kind != kind) throw new InvalidOperationException("Frozen export kind is immutable.");
                ValidateSeal(existing);
                result = Summary(existing); return;
            }
            using var scope = kind == ProjectionImportKind.AuthoritativeFrozen
                ? await runtime.EnterExportAsync(request.OperationId, request.Owner, request.ClaimNumber, ct)
                : await runtime.EnterDerivedExportAsync(request.OperationId, request.Owner, request.ClaimNumber, ct);
            if (runtime.Current?.TenantId != request.TenantId || runtime.Current?.OperationId != request.OperationId)
                throw new InvalidOperationException("The export is outside its durable operation tenant.");
            var state = new FrozenExportState { Id = request.ExportId, OperationId = request.OperationId,
                TenantId = request.TenantId, Owner = request.Owner, GenerationId = request.GenerationId, ClaimNumber = request.ClaimNumber,
                SourceHead = await LogHead(ct), Kind = kind };
            db.Add(state); await db.SaveChangesAsync(ct);
            var writer = new Writer(db, serializer, contracts, exporter.ContractTypes, request);
            await exporter.ExportAsync(request, writer, ct);
            await writer.SealAsync(ct);
            state.FactCount = writer.FactCount; state.ChunkCount = writer.ChunkCount; state.Digest = writer.ExportDigest;
            state.Sealed = true; state.BindingDigest = BindingDigest(state);
            await db.SaveChangesAsync(ct);
            result = Summary(state);
        }, ct);
        return result!;
    }

    public Task<FrozenExportSummary> GuardedFreezeAsync(FrozenExportRequest request, ProjectionRebuildWorkerLease lease, CancellationToken ct = default)
    {
        ProjectionEffectLease.Binding(lease, request.OperationId, request.TenantId, request.GenerationId, request.ClaimNumber);
        return runtime.WithWorkerLeaseAsync(lease, () => FreezeAsync(request, ct), ct);
    }
    public Task<FrozenExportSummary> GuardedFreezeDerivedAsync(FrozenExportRequest request, ProjectionRebuildWorkerLease lease, CancellationToken ct = default)
    {
        ProjectionEffectLease.Binding(lease, request.OperationId, request.TenantId, request.GenerationId, request.ClaimNumber);
        return runtime.WithWorkerLeaseAsync(lease, () => FreezeDerivedAsync(request, ct), ct);
    }
    public Task<long> GuardedDrainAsync(Guid operationId, string owner, long claim, Guid gateToken, Guid tenantId, ProjectionRebuildWorkerLease lease, CancellationToken ct = default)
    {
        if (lease.ClaimNumber != claim || lease.TenantId != tenantId || lease.OperationId != operationId) throw new InvalidOperationException("Frozen drain worker lease differs.");
        return runtime.WithWorkerLeaseAsync(lease, () => DrainAsync(operationId, owner, claim, gateToken, tenantId, ct), ct);
    }
    public async Task<FrozenChunkResult> ReadChunkAsync(Guid exportId, Guid tenantId, string owner, long number, CancellationToken ct = default)
    {
        if (exportId == Guid.Empty || tenantId == Guid.Empty || number < 0) throw new InvalidOperationException("Invalid frozen chunk cursor.");
        var state = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == exportId && x.TenantId == tenantId && x.Owner == owner, ct);
        ValidateSeal(state);
        if (number >= state.ChunkCount)
        {
            if (number != state.ChunkCount) throw new InvalidOperationException("The chunk cursor is out of range.");
            return new(Summary(state), number, number, true, [], RebuildProofs.Digest([]));
        }
        var chunk = await db.Set<FrozenExportChunk>().AsNoTracking().SingleAsync(x => x.ExportId == exportId && x.Number == number, ct);
        if (chunk.FactCount is < 1 or > 1000 || chunk.PayloadBytes is < 1 or > MaximumBytes || state.FactCount is < 0 or > 100000)
            throw new InvalidOperationException("Frozen chunk bounds failed validation.");
        var sealedHashes = await db.Set<FrozenExportFact>().AsNoTracking().Where(x => x.ExportId == exportId).OrderBy(x => x.Ordinal)
            .Select(x => x.Digest).Take(100001).ToArrayAsync(ct);
        if (sealedHashes.Length != state.FactCount || sealedHashes.Any(x => !RebuildProofs.IsDigest(x)) || Digest(sealedHashes) != state.Digest)
            throw new InvalidOperationException("Frozen export seal count/hash differs from its immutable facts.");
        var query = db.Set<FrozenExportFact>().AsNoTracking().Where(x => x.ExportId == exportId && x.ChunkNumber == number);
        var sizes = await query.Select(x => x.Payload.Length).Take(1001).ToArrayAsync(ct);
        if (sizes.Length != chunk.FactCount || sizes.Any(x => x < 1 || x > MaximumBytes) || sizes.Sum(x => (long)x) != chunk.PayloadBytes)
            throw new InvalidOperationException("Frozen chunk has malformed/oversize payload metadata.");
        var facts = await query.OrderBy(x => x.Ordinal).Take(1001).ToArrayAsync(ct);
        if (facts.Length != chunk.FactCount || facts.Sum(x => x.Payload.Length) != chunk.PayloadBytes || Digest(facts.Select(x => x.Digest)) != chunk.Digest)
            throw new InvalidOperationException("Frozen chunk count/hash does not match durable evidence.");
        foreach (var fact in facts)
        {
            var publisherType = contracts.Resolve(fact.ContractName);
            if (publisherType.Assembly.GetName().Name != owner && publisherType.Assembly.GetName().Name != owner + ".Contracts")
                throw new InvalidOperationException("Frozen fact is outside its publisher owner.");
            using var doc = Decode(fact.Payload);
            if (fact.TenantId != tenantId || Scope(doc.RootElement, "TenantId") != tenantId ||
                Scope(doc.RootElement, "CompanyId", true) != fact.CompanyId ||
                Scope(doc.RootElement, "EventId") != fact.EventId ||
                FrozenReferenceIdentity.FactHash(fact.ContractName, fact.EventId, fact.Payload) != fact.Digest ||
                FrozenReferenceIdentity.EventId(exportId, owner, fact.SourceKey, fact.SourceVersion, fact.ContractName) != fact.EventId)
                throw new InvalidOperationException("Frozen fact scope/identity/hash failed validation.");
        }
        return new(Summary(state), number, number + 1, number + 1 == state.ChunkCount, facts, chunk.Digest);
    }

    public Task<IDisposable> EnterAuthoritativeImportAsync(Guid operationId, string consumerOwner, long claimNumber,
        Guid exportId, long factOrdinal, CancellationToken ct = default) =>
        EnterImport(operationId, consumerOwner, claimNumber, exportId, factOrdinal, ProjectionImportKind.AuthoritativeFrozen, ct);
    public Task<IDisposable> EnterDerivedImportAsync(Guid operationId, string consumerOwner, long claimNumber,
        Guid exportId, long factOrdinal, CancellationToken ct = default) =>
        EnterImport(operationId, consumerOwner, claimNumber, exportId, factOrdinal, ProjectionImportKind.DerivedReconciliation, ct);

    private async Task<IDisposable> EnterImport(Guid operationId, string consumerOwner, long claimNumber,
        Guid exportId, long ordinal, ProjectionImportKind expectedKind, CancellationToken ct)
    {
        if (!ReferenceEquals(db, runtime.Context) || exportId == Guid.Empty || ordinal < 0)
            throw new InvalidOperationException("Invalid sealed import identity/context.");
        IDisposable? execution = null;
        try
        {
            await runtime.Mutate(async () =>
            {
                var state = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == exportId, ct);
                if (!state.Sealed || state.OperationId != operationId || state.Kind != expectedKind || ordinal >= state.FactCount)
                    throw new InvalidOperationException("Import requires the exact separate sealed source/derived export.");
                var fact = await db.Set<FrozenExportFact>().AsNoTracking().Where(x => x.ExportId == exportId && x.Ordinal == ordinal)
                    .Select(x => new { x.ChunkNumber }).SingleAsync(ct);
                var chunk = await ReadChunkAsync(exportId, state.TenantId, state.Owner, fact.ChunkNumber, ct);
                var saved = chunk.Facts.Single(x => x.Ordinal == ordinal);
                var type = contracts.Resolve(saved.ContractName);
                IFrozenReferenceExporter source = expectedKind == ProjectionImportKind.AuthoritativeFrozen
                    ? byOwner.GetValueOrDefault(state.Owner) ?? throw new InvalidOperationException("MissingFrozenExporter")
                    : derivedByOwner.GetValueOrDefault(state.Owner) ?? throw new InvalidOperationException("MissingDerivedFrozenExporter");
                if (!source.ContractTypes.Contains(type) || (type.Assembly.GetName().Name != state.Owner && type.Assembly.GetName().Name != state.Owner + ".Contracts") ||
                    saved.EventId != FrozenReferenceIdentity.EventId(exportId, state.Owner, saved.SourceKey, saved.SourceVersion, saved.ContractName))
                    throw new InvalidOperationException("Sealed fact contract/source identity is outside the publisher manifest.");
                // Use the actual package's closed generic decoder. Normalized identity hashing is identical
                // to ReliableHandler, including dates, escaping, property order and publisher CLR contract.
                var decoder = typeof(IEventSerializer).GetMethods().Single(x => x.Name == "DeserializePayload" && x.IsGenericMethodDefinition);
                var actual = decoder.MakeGenericMethod(type).Invoke(serializer, [saved.Payload]) as IIntegrationEvent
                    ?? throw new InvalidOperationException("Invalid sealed publisher contract.");
                if (actual.EventId != saved.EventId) throw new InvalidOperationException("Sealed event identity differs from the publisher contract.");
                var canonicalHash = RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(actual, type));
                var provenance = new ProjectionImportProvenance(exportId, state.Owner, ordinal, saved.EventId,
                    saved.ContractName, canonicalHash, expectedKind);
                execution = await runtime.EnterValidatedImportAsync(operationId, consumerOwner, saved.TenantId,
                    saved.CompanyId, state.GenerationId, claimNumber, provenance, ct);
            }, ct);
            return execution!;
        }
        catch { execution?.Dispose(); throw; }
    }

    /// <summary>Fenced source owner drain scans actual unpublished owned contracts and actual payload tenant.</summary>
    public async Task<long> DrainAsync(Guid operationId, string owner, long claim, Guid gateToken, Guid tenantId, CancellationToken ct = default)
    {
        if (!byOwner.TryGetValue(owner, out var exporter)) throw new InvalidOperationException("MissingFrozenExporter");
        long head = 0;
        await runtime.Mutate(async () =>
        {
            var gate = await runtime.LockClaim(operationId, owner, claim, ct);
            if (gate.TenantId != tenantId || !gate.Fenced || gate.GateToken != gateToken) throw new InvalidOperationException("The exact owner/tenant fence is required.");
            var names = exporter.ContractTypes.SelectMany(t => new[] { t.FullName!, t.AssemblyQualifiedName! }).ToArray();
            var query = db.Set<OutboxMessage>().AsNoTracking().Where(x => !x.IsPublished && names.Contains(x.TypeName));
            // Finite scan is fail-closed: a truncated scan never becomes a drain proof. Inspect lengths
            // server-side before loading blobs, then load at most one bounded payload at a time.
            var pending = await query.OrderBy(x => x.Id).Select(x => new { x.Id, Bytes = x.Payload.Length }).Take(1001).ToArrayAsync(ct);
            if (pending.Length > 1000) throw new InvalidOperationException("DrainScanLimitExceeded");
            foreach (var row in pending)
            {
                if (row.Bytes > MaximumBytes) throw new InvalidOperationException("An owned outbox envelope exceeds the finite drain bound.");
                var bytes = await query.Where(x => x.Id == row.Id).Select(x => x.Payload).SingleAsync(ct);
                using var doc = Decode(bytes);
                if (Scope(doc.RootElement, "TenantId") == tenantId) throw new InvalidOperationException("Owned outbox has not drained (including poison/deadletter/leased rows).");
            }
            head = await LogHead(ct);
            await runtime.RecordDrainAsync(operationId, owner, claim, gateToken, head, ct);
        }, ct);
        return head;
    }
    private async Task<long> LogHead(CancellationToken ct) => await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
    private static string BindingDigest(FrozenExportState x) => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(new
    { x.Id, x.OperationId, x.TenantId, x.Owner, x.GenerationId, x.ClaimNumber, x.SourceHead, x.FactCount, x.ChunkCount, x.Kind, x.Digest }));
    private static void ValidateSeal(FrozenExportState state)
    {
        if (!state.Sealed || !Enum.IsDefined(state.Kind) || !RebuildProofs.IsDigest(state.Digest) ||
            !RebuildProofs.IsDigest(state.BindingDigest) || state.BindingDigest != BindingDigest(state))
            throw new InvalidOperationException("Frozen export seal/binding is invalid or incomplete.");
    }
    private static FrozenExportSummary Summary(FrozenExportState x) => new(x.Id, x.SourceHead, x.FactCount, x.ChunkCount, x.Digest);
    private static void Match(FrozenExportState x, FrozenExportRequest r)
    {
        if (x.OperationId != r.OperationId || x.TenantId != r.TenantId || x.Owner != r.Owner || x.GenerationId != r.GenerationId)
            throw new InvalidOperationException("Frozen export identity/binding is immutable.");
    }
    private static void Validate(FrozenExportRequest r)
    {
        if (r.OperationId == Guid.Empty || r.ExportId == Guid.Empty || r.TenantId == Guid.Empty || r.GenerationId == Guid.Empty || r.ClaimNumber <= 0 || r.ChunkSize is < 1 or > 1000)
            throw new InvalidOperationException("Invalid frozen export request.");
    }
    private static string Digest(IEnumerable<string> hashes) => RebuildProofs.Digest(Encoding.UTF8.GetBytes(string.Join("\n", hashes)));
    internal static JsonDocument Decode(byte[] bytes)
    {
        if (bytes.Length > MaximumBytes) throw new InvalidOperationException("Compressed reference fact exceeds 1 MiB.");
        using var input = new MemoryStream(bytes, false);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[8192]; int read;
        while ((read = gzip.Read(buffer)) != 0) { if (output.Length + read > MaximumBytes) throw new InvalidOperationException("Expanded reference fact exceeds 1 MiB."); output.Write(buffer, 0, read); }
        return JsonDocument.Parse(output.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
    }
    internal static Guid Scope(JsonElement json, string name, bool optional = false)
    {
        var values = json.EnumerateObject().Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (optional && values.Length == 0) return Guid.Empty;
        if (values.Length != 1 || values[0].Value.ValueKind != JsonValueKind.String || !values[0].Value.TryGetGuid(out var id) || (!optional && id == Guid.Empty))
            throw new InvalidOperationException("Reference fact contains missing/ambiguous/invalid scope or identity.");
        return id;
    }
    private sealed class Writer(DbContext db, IEventSerializer serializer, FrozenContractRegistry registry,
        IReadOnlyCollection<Type> allowed, FrozenExportRequest request) : IFrozenReferenceWriter
    {
        private readonly List<FrozenExportFact> chunk = [];
        private readonly List<string> all = [];
        private readonly HashSet<Guid> seen = [];
        private bool sealedWriter;
        public long FactCount { get; private set; }
        public long ChunkCount { get; private set; }
        public string ExportDigest { get; private set; } = "";
        public async Task WriteAsync(IIntegrationEvent fact, string sourceKey, long sourceVersion, CancellationToken ct)
        {
            if (sealedWriter || FactCount >= 100000) throw new InvalidOperationException("Frozen writer is sealed or exceeds the finite fact bound.");
            var type = fact.GetType();
            if (!allowed.Contains(type)) throw new InvalidOperationException("Exporter attempted a foreign/unlisted contract.");
            var name = registry.Name(type);
            var eventId = FrozenReferenceIdentity.EventId(request.ExportId, request.Owner, sourceKey, sourceVersion, name);
            if (!seen.Add(eventId)) throw new InvalidOperationException("Duplicate source fact identity in one frozen export.");
            var json = JsonSerializer.SerializeToNode(fact, type) as JsonObject ?? throw new InvalidOperationException("Invalid contract object.");
            var keys = json.Select(x => x.Key).Where(x => string.Equals(x, "EventId", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (keys.Length != 1) throw new InvalidOperationException("Contract must expose exactly one event identity.");
            json[keys[0]] = eventId;
            var raw = Encoding.UTF8.GetBytes(json.ToJsonString());
            if (raw.Length > MaximumBytes) throw new InvalidOperationException("Expanded reference fact exceeds 1 MiB.");
            var clone = JsonSerializer.Deserialize(raw, type) as IIntegrationEvent ?? throw new InvalidOperationException("Invalid publisher contract.");
            if (clone.EventId != eventId) throw new InvalidOperationException("Contract event identity could not be frozen.");
            var bytes = (byte[])Serialize.MakeGenericMethod(type).Invoke(serializer, [clone])!;
            using var doc = Decode(bytes);
            var tenant = Scope(doc.RootElement, "TenantId"); var company = Scope(doc.RootElement, "CompanyId", true);
            if (tenant != request.TenantId) throw new InvalidOperationException("Exporter fact crossed tenant scope.");
            if (chunk.Count != 0 && (chunk.Count >= request.ChunkSize || chunk.Sum(x => x.Payload.Length) + bytes.Length > MaximumBytes)) await Flush(ct);
            var hash = FrozenReferenceIdentity.FactHash(name, eventId, bytes);
            chunk.Add(new FrozenExportFact { ExportId = request.ExportId, Ordinal = FactCount++, ChunkNumber = ChunkCount, ContractName = name,
                SourceKey = sourceKey, SourceVersion = sourceVersion, EventId = eventId, TenantId = tenant, CompanyId = company, Payload = bytes, Digest = hash });
            all.Add(hash);
        }
        private async Task Flush(CancellationToken ct)
        {
            if (chunk.Count == 0) return;
            db.Add(new FrozenExportChunk { ExportId = request.ExportId, Number = ChunkCount++, FirstOrdinal = chunk[0].Ordinal,
                FactCount = chunk.Count, PayloadBytes = chunk.Sum(x => x.Payload.Length), Digest = Digest(chunk.Select(x => x.Digest)) });
            db.AddRange(chunk); await db.SaveChangesAsync(ct); chunk.Clear();
        }
        public async Task SealAsync(CancellationToken ct) { if (sealedWriter) throw new InvalidOperationException("Writer was already sealed."); await Flush(ct); sealedWriter = true; ExportDigest = Digest(all); }
    }
}
