using System.Data;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed record ProjectionDatasetSource(string Publisher, Type ContractType, string SourceAlias, Guid ExportId, ProjectionImportKind Kind);
public sealed record SealProjectionDatasetRequest(Guid OperationId, Guid TenantId, Guid GenerationId, string ConsumerOwner,
    long ClaimNumber, IReadOnlyList<ProjectionDatasetSource> Sources, long Head, ProjectionRebuildWorkerLease? Lease = null);
public sealed record SealFinalProjectionDatasetRequest(Guid InitialDatasetId, string ConsumerOwner, ProjectionRebuildWorkerLease Lease);
public sealed record SealedProjectionDatasetSource(string Publisher, string ContractName, string SourceAlias, Guid ExportId,
    ProjectionImportKind Kind, string SnapshotBindingDigest, string SnapshotDigest, long SourceHead, long FactCount,
    long ChunkCount, Guid GateToken, long DrainedThrough);
public sealed class ProjectionDatasetSeal
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid GenerationId { get; set; }
    public string ConsumerOwner { get; set; } = "";
    public string ConsumerManifestDigest { get; set; } = "";
    public string SourceManifestDigest { get; set; } = "";
    public string InitialDrainBindingDigest { get; set; } = "";
    public Guid InitialDatasetId { get; set; }
    public string FinalDrainBindingDigest { get; set; } = "";
    public string SourcesJson { get; set; } = "[]";
    public long FrozenHead { get; set; }
    public long Head { get; set; }
    public long CreationClaim { get; set; }
    public string BindingDigest { get; set; } = "";
    public bool Sealed { get; set; }
}
public sealed class ProjectionDatasetSelection
{
    public Guid OperationId { get; set; }
    public string ConsumerOwner { get; set; } = "";
    public Guid GenerationId { get; set; }
    public Guid DatasetId { get; set; }
    public long Version { get; set; } = 1;
}
public static class ProjectionDatasetModel
{
    public static ModelBuilder AddProjectionDatasetEntities(this ModelBuilder model)
    {
        model.Entity<ProjectionDatasetSeal>(b =>
        {
            b.ToTable("__Setup_ProjectionDatasetSeals"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.ConsumerOwner).HasMaxLength(120);
            b.Property(x => x.ConsumerManifestDigest).HasMaxLength(64); b.Property(x => x.SourceManifestDigest).HasMaxLength(64); b.Property(x => x.InitialDrainBindingDigest).HasMaxLength(64);
            b.Property(x => x.FinalDrainBindingDigest).HasMaxLength(64); b.Property(x => x.BindingDigest).HasMaxLength(64); b.HasIndex(x => new { x.OperationId, x.ConsumerOwner, x.GenerationId });
        });
        model.Entity<ProjectionDatasetSelection>(b =>
        {
            b.ToTable("__Setup_ProjectionDatasetSelections"); b.HasKey(x => new { x.OperationId, x.ConsumerOwner, x.GenerationId });
            b.Property(x => x.ConsumerOwner).HasMaxLength(120); b.Property(x => x.Version).IsConcurrencyToken();
        });
        return model;
    }
}

/// <summary>Root-owned immutable source dataset and bounded typed reader. No owner master, handler or shadow query supplies expected facts.</summary>
public sealed class ProjectionDatasetCoordinator(OberstoneDbContext db, ProjectionEpochRuntime runtime,
    FrozenExportCoordinator frozen, FrozenContractRegistry contracts, IEventSerializer serializer, IServiceProvider services)
    : IFrozenProjectionFactReader, IProjectionProgressEvidenceReader
{
    private static readonly MethodInfo Deserialize = typeof(IEventSerializer).GetMethods().Single(x => x.Name == "DeserializePayload" && x.IsGenericMethodDefinition);
    public async Task<ProjectionFactDataset> SealAsync(SealProjectionDatasetRequest request, CancellationToken ct = default)
    {
        if (request.Sources.Count is < 1 or > 100 || request.Head < 0 || request.Sources.Any(x => string.IsNullOrWhiteSpace(x.SourceAlias) || x.SourceAlias.Length > 120 ||
            string.IsNullOrWhiteSpace(x.Publisher) || x.ExportId == Guid.Empty || !Enum.IsDefined(x.Kind))) throw new InvalidOperationException("Invalid bounded dataset source declaration.");
        var requested = request.Sources.ToArray();
        if (requested.DistinctBy(x => (x.SourceAlias, x.Kind)).Count() != requested.Length || requested.GroupBy(x => x.SourceAlias).Any(g => g.Select(x => (x.Publisher, x.ContractType)).Distinct().Count() != 1) ||
            requested.GroupBy(x => x.ContractType).Any(g => g.Select(x => x.SourceAlias).Distinct().Count() != 1)) throw new InvalidOperationException("Dataset source aliases/contracts/kinds are ambiguous.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            ProjectionEffectLease.Binding(request.Lease, request.OperationId, request.TenantId, request.GenerationId, request.ClaimNumber);
            await ProjectionEffectLease.AssertAsync(db, request.OperationId, request.Lease, ct);
            using (await runtime.EnterStandbyAsync(request.OperationId, request.ConsumerOwner, Guid.Empty, request.ClaimNumber, ct))
            {
                if (runtime.Current!.TenantId != request.TenantId || runtime.Current.GenerationId != request.GenerationId) throw new InvalidOperationException("Dataset differs from its durable consumer operation.");
                await runtime.GuardWriteAsync(request.ConsumerOwner, request.TenantId, ct);
            }
            var manifest = ProjectionReplayCoordinator.ClosedConsumerManifestDigest(services, request.ConsumerOwner);
            var builders = services.GetServices<IOwnerExpectedProjectionBuilder>().Where(x => x.Owner == request.ConsumerOwner).ToArray();
            if (builders.Length != 1) throw new InvalidOperationException("MissingOrAmbiguousIndependentOwnerSourceManifest");
            var declaredSources = builders[0].SourceContracts.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).ToArray();
            var submittedSources = requested.Select(x => new ProjectionSourceContract(x.Publisher, contracts.Name(x.ContractType), x.SourceAlias)).Distinct().OrderBy(x => x.SourceAlias, StringComparer.Ordinal).ToArray();
            if (!declaredSources.SequenceEqual(submittedSources)) throw new InvalidOperationException("Canonical source aliases/publishers/contracts differ from the actual closed independent owner manifest.");
            var roleContracts = services.GetServices<ProjectionHandlerRegistration>().Distinct().Where(x => x.Owner == request.ConsumerOwner && x.Role == RebuildHandlerRole.Projection).Select(x => x.EventType).Distinct().ToHashSet();
            if (!roleContracts.SetEquals(requested.Select(x => x.ContractType))) throw new InvalidOperationException("Canonical source manifest must cover every actual closed consumer projection contract, not a caller-selected subset.");
            var initial = await InitialDrain(request.OperationId, request.ClaimNumber, ct);
            var initialGates = initial is null ? [] : JsonSerializer.Deserialize<ProjectionFencedSource[]>(initial.GatesJson) ?? throw new InvalidOperationException("Missing immutable initial gate manifest.");
            var sources = new List<SealedProjectionDatasetSource>();
            foreach (var input in requested.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).ThenBy(x => x.Kind))
            {
                var name = contracts.Name(input.ContractType);
                var declared = input.Kind == ProjectionImportKind.AuthoritativeFrozen
                    ? services.GetServices<IFrozenReferenceExporter>().Any(x => x.Owner == input.Publisher && x.ContractTypes.Contains(input.ContractType))
                    : services.GetServices<IFrozenDerivedReferenceExporter>().Any(x => x.Owner == input.Publisher && x.ContractTypes.Contains(input.ContractType));
                if (!declared) throw new InvalidOperationException("The exact snapshot kind/publisher does not export this closed contract.");
                if (input.ContractType.Assembly.GetName().Name != input.Publisher + ".Contracts") throw new InvalidOperationException("Closed dataset contract is not owned by the declared publisher.");
                var registered = services.GetServices<ProjectionHandlerRegistration>().Distinct().Any(x => x.Owner == request.ConsumerOwner && x.Role == RebuildHandlerRole.Projection && x.EventType == input.ContractType);
                if (!registered) throw new InvalidOperationException("The consumer does not have the exact closed projection source contract.");
                var export = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == input.ExportId, ct);
                if (!export.Sealed || export.OperationId != request.OperationId || export.TenantId != request.TenantId || export.GenerationId != request.GenerationId || export.Owner != input.Publisher || export.Kind != input.Kind)
                    throw new InvalidOperationException("Dataset borrowed source snapshot binding differs.");
                await frozen.ReadChunkAsync(export.Id, request.TenantId, export.Owner, export.ChunkCount, ct); // Authentic seal, including empty snapshots.
                var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == request.TenantId && x.Owner == input.Publisher, ct);
                if (gate.OperationId != request.OperationId || gate.StandbyGeneration != request.GenerationId || !gate.Fenced || gate.GateToken == Guid.Empty || gate.DrainedThrough < 0)
                    throw new InvalidOperationException("Canonical sources require actual held publisher fences and durable outbox drain proofs before snapshots.");
                if (initial is not null && initialGates.Single(x => x.Owner == input.Publisher).GateToken != gate.GateToken)
                    throw new InvalidOperationException("Borrowed snapshot does not retain its immutable initial publisher fence token.");
                sources.Add(new(input.Publisher, name, input.SourceAlias, export.Id, export.Kind, export.BindingDigest, export.Digest, export.SourceHead, export.FactCount, export.ChunkCount, gate.GateToken, initial?.LogHead ?? gate.DrainedThrough));
            }
            var drainHead = sources.Max(x => x.DrainedThrough);
            if (sources.Any(x => x.SourceHead < drainHead)) throw new InvalidOperationException("All required publisher drains must precede every canonical snapshot.");
            var frozenHead = sources.Min(x => x.SourceHead);
            var head = await LogHead(ct);
            if (request.Head < frozenHead || request.Head > head) throw new InvalidOperationException("Dataset delta watermark is not within the actual sealed/global log range.");
            var initialDigest = initial?.BindingDigest ?? "";
            var sourceManifest = SourceDigest(initialDigest, sources.ToArray());
            var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { request.OperationId, request.TenantId, request.GenerationId, request.ConsumerOwner, manifest, sourceManifest, frozenHead, request.Head })).AsSpan(0, 16));
            var row = await db.Set<ProjectionDatasetSeal>().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null)
            {
                row = new() { Id = id, OperationId = request.OperationId, TenantId = request.TenantId, GenerationId = request.GenerationId,
                    ConsumerOwner = request.ConsumerOwner, ConsumerManifestDigest = manifest, SourceManifestDigest = sourceManifest, InitialDrainBindingDigest = initialDigest, SourcesJson = JsonSerializer.Serialize(sources),
                    FrozenHead = frozenHead, Head = request.Head, CreationClaim = request.ClaimNumber, Sealed = true };
                row.BindingDigest = HeaderDigest(row); db.Add(row);
            }
            else ValidateHeader(row);
            var selected = await db.Set<ProjectionDatasetSelection>().SingleOrDefaultAsync(x => x.OperationId == request.OperationId && x.ConsumerOwner == request.ConsumerOwner && x.GenerationId == request.GenerationId, ct);
            if (selected is null) db.Add(new ProjectionDatasetSelection { OperationId = request.OperationId, ConsumerOwner = request.ConsumerOwner, GenerationId = request.GenerationId, DatasetId = row.Id });
            else if (selected.DatasetId != row.Id) { selected.DatasetId = row.Id; selected.Version++; }
            await db.SaveChangesAsync(ct); await ProjectionEffectLease.AssertAsync(db, request.OperationId, request.Lease, ct); await tx.CommitAsync(ct); return Dataset(row, sources, request.ClaimNumber);
        }
        catch { await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); throw; }
    }

    /// <summary>Metadata-only final dataset. Its head comes exclusively from authenticated immutable final drainage.
    /// Original authoritative/derived seals and source manifest are borrowed unchanged; no post-publication import.</summary>
    public Task<ProjectionFactDataset> SealFinalAsync(SealFinalProjectionDatasetRequest request, CancellationToken ct = default) =>
        runtime.WithWorkerLeaseAsync(request.Lease, async () =>
        {
            var lease = request.Lease;
            var initial = await db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == request.InitialDatasetId, ct);
            if (initial.InitialDatasetId != Guid.Empty || initial.FinalDrainBindingDigest != "") throw new InvalidOperationException("Final datasets require the original initial dataset, not chained finals.");
            ProjectionEffectLease.Binding(lease, initial.OperationId, initial.TenantId, initial.GenerationId, lease.ClaimNumber);
            if (initial.ConsumerOwner != request.ConsumerOwner) throw new InvalidOperationException("Final source loan owner differs.");
            var initialFacts = Dataset(initial, Sources(initial), lease.ClaimNumber);
            await ValidateDataset(initialFacts, ct);
            var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == lease.TenantId && x.Owner == request.ConsumerOwner, ct);
            using var scope = await runtime.EnterPostPublicationVerificationAsync(lease.OperationId, request.ConsumerOwner, lease.ClaimNumber, gate.GateToken, ct);
            if (gate.PreparedThrough != initial.Head) throw new InvalidOperationException("Final source loan must be the exact genuinely prepared initial range.");
            await ReadAsync(initialFacts.Binding, ct); // Exact original imported streams and initial log completion, never max-any-cursor.
            var final = await ProjectionFenceDrainCoordinator.ReadFinalEvidenceAsync(db, services, lease.OperationId, lease.ClaimNumber, ct);
            if (final.LogHead < initial.Head) throw new InvalidOperationException("Final drain cannot regress the prepared source range.");
            var selected = await db.Set<ProjectionDatasetSelection>().SingleAsync(x => x.OperationId == lease.OperationId && x.ConsumerOwner == request.ConsumerOwner && x.GenerationId == lease.NewGeneration, ct);
            var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { initial.Id, FinalDrainBindingDigest = final.BindingDigest, final.LogHead })).AsSpan(0, 16));
            if (selected.DatasetId != initial.Id && selected.DatasetId != id) throw new InvalidOperationException("The source loan is not the exact selected prepared/final dataset.");
            var row = await db.Set<ProjectionDatasetSeal>().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null)
            {
                row = new() { Id = id, OperationId = initial.OperationId, TenantId = initial.TenantId, GenerationId = initial.GenerationId,
                    ConsumerOwner = initial.ConsumerOwner, ConsumerManifestDigest = initial.ConsumerManifestDigest, SourceManifestDigest = initial.SourceManifestDigest,
                    InitialDrainBindingDigest = initial.InitialDrainBindingDigest, InitialDatasetId = initial.Id, FinalDrainBindingDigest = final.BindingDigest,
                    SourcesJson = initial.SourcesJson, FrozenHead = initial.FrozenHead, Head = final.LogHead, CreationClaim = lease.ClaimNumber, Sealed = true };
                row.BindingDigest = HeaderDigest(row); db.Add(row);
            }
            else
            {
                Sources(row);
                if (row.InitialDatasetId != initial.Id || row.FinalDrainBindingDigest != final.BindingDigest || row.Head != final.LogHead || row.SourcesJson != initial.SourcesJson || row.SourceManifestDigest != initial.SourceManifestDigest || row.FrozenHead != initial.FrozenHead)
                    throw new InvalidOperationException("Immutable final source loan has changed.");
            }
            selected.DatasetId = id; selected.Version++; await db.SaveChangesAsync(ct);
            return Dataset(row, Sources(row), lease.ClaimNumber);
        }, ct);
    public async Task<ProjectionFactDataset> ReadFinalDatasetAsync(Guid datasetId, string owner, ProjectionRebuildWorkerLease lease, CancellationToken ct = default)
    {
        await ProjectionEffectLease.AssertAsync(db, lease.OperationId, lease, ct);
        var row = await db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == datasetId, ct);
        if (row.InitialDatasetId == Guid.Empty || !RebuildProofs.IsDigest(row.FinalDrainBindingDigest) || row.ConsumerOwner != owner) throw new InvalidOperationException("An authentic sealed final dataset for this consumer is required.");
        ProjectionEffectLease.Binding(lease, row.OperationId, row.TenantId, row.GenerationId, lease.ClaimNumber);
        var dataset = Dataset(row, Sources(row), lease.ClaimNumber); await ValidateDataset(dataset, ct);
        var selection = await db.Set<ProjectionDatasetSelection>().AsNoTracking().SingleAsync(x => x.OperationId == lease.OperationId && x.ConsumerOwner == owner && x.GenerationId == lease.NewGeneration, ct);
        if (selection.DatasetId != datasetId) throw new InvalidOperationException("Final replay requires the exact selected final dataset.");
        var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == lease.TenantId && x.Owner == owner, ct);
        using var scope = await runtime.EnterPostPublicationVerificationAsync(lease.OperationId, owner, lease.ClaimNumber, gate.GateToken, ct);
        return dataset;
    }
    public async Task<ProjectionFactDataset> SelectedDatasetAsync(Guid operation, string owner, Guid tenant, Guid generation, long claim, CancellationToken ct = default)
    {
        await ValidateClaim(operation, owner, tenant, generation, claim, ct);
        var selection = await db.Set<ProjectionDatasetSelection>().AsNoTracking().SingleAsync(x => x.OperationId == operation && x.ConsumerOwner == owner && x.GenerationId == generation, ct);
        var row = await db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == selection.DatasetId, ct);
        ValidateHeader(row); var sources = Sources(row);
        var dataset = Dataset(row, sources, claim); await ValidateDataset(dataset, ct); return dataset;
    }

    public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset, [EnumeratorCancellation] CancellationToken ct = default) where T : class
    {
        var (row, sources) = await ValidateDataset(dataset, ct);
        if (!contracts.Contains(typeof(T)) || !typeof(IIntegrationEvent).IsAssignableFrom(typeof(T))) throw new InvalidOperationException("Typed canonical source is outside the actual closed publisher registry.");
        var matching = sources.Where(x => x.ContractName == typeof(T).FullName).OrderBy(x => x.Kind).ToArray();
        if (matching.Length == 0) throw new InvalidOperationException("Typed canonical contract is outside the sealed dataset manifest.");
        using var execution = await ReadonlyScope(dataset.Binding, ct);
        foreach (var source in matching)
        {
            for (long number = 0; number < source.ChunkCount; number++)
            {
                var chunk = await frozen.ReadChunkAsync(source.ExportId, row.TenantId, source.Publisher, number, ct);
                foreach (var fact in chunk.Facts.Where(x => x.ContractName == source.ContractName).OrderBy(x => x.Ordinal))
                {
                    ct.ThrowIfCancellationRequested(); var actual = Decode<T>(fact.Payload, row.TenantId, fact.CompanyId, fact.EventId);
                    yield return new(actual, source.Kind == ProjectionImportKind.AuthoritativeFrozen ? ProjectionFactOrigin.AuthoritativeFrozen : ProjectionFactOrigin.DerivedFrozen,
                        fact.Ordinal, source.SourceAlias, source.ExportId, PayloadDigest(actual));
                }
            }
        }
        long cursor = row.FrozenHead;
        while (cursor < row.Head)
        {
            var metadata = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber > cursor && x.SequenceNumber <= row.Head)
                .OrderBy(x => x.SequenceNumber).Select(x => new { x.SequenceNumber, x.EventId, x.TypeName, Bytes = x.Payload.Length }).Take(dataset.BatchSize).ToArrayAsync(ct);
            if (metadata.Length == 0) throw new InvalidOperationException("Canonical delta log range is incomplete.");
            foreach (var entry in metadata)
            {
                if (entry.SequenceNumber != cursor + 1) throw new InvalidOperationException("Canonical delta log contains a global offset gap.");
                cursor = entry.SequenceNumber;
                if (entry.TypeName != typeof(T).FullName && entry.TypeName != typeof(T).AssemblyQualifiedName) continue;
                if (entry.Bytes is < 1 or > ProjectionReplayCoordinator.MaximumPayloadBytes) throw new InvalidOperationException("Potential canonical source delta exceeds the compressed bound.");
                var bytes = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber == entry.SequenceNumber).Select(x => x.Payload).SingleAsync(ct);
                using var document = Json(bytes); var tenant = GuidField(document.RootElement, "TenantId");
                var company = GuidField(document.RootElement, "CompanyId", true); var eventId = GuidField(document.RootElement, "EventId");
                if (eventId != entry.EventId) throw new InvalidOperationException("Canonical log envelope identity differs from its payload.");
                if (tenant != row.TenantId) continue;
                var actual = Decode<T>(bytes, tenant, company, eventId);
                yield return new(actual, ProjectionFactOrigin.PostFreezeDelta, entry.SequenceNumber, matching[0].SourceAlias, Guid.Empty, PayloadDigest(actual));
            }
        }
    }

    public async Task<ProjectionProgressEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default)
    {
        var row = await db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == binding.DatasetId, ct);
        var dataset = Dataset(row, Sources(row), binding.ClaimNumber);
        if (dataset.Binding != binding) throw new InvalidOperationException("Progress request differs from the exact sealed dataset binding.");
        var (_, sources) = await ValidateDataset(dataset, ct); using var execution = await ReadonlyScope(binding, ct);
        var proofs = new List<object>();
        foreach (var source in sources.DistinctBy(x => x.ExportId))
        {
            var phase = source.Kind == ProjectionImportKind.AuthoritativeFrozen ? ProjectionReplayPhase.AuthoritativeFacts : ProjectionReplayPhase.DerivedFacts;
            var digest = Digest(new { ExportId = source.ExportId, Digest = source.SnapshotDigest, BindingDigest = source.SnapshotBindingDigest, Kind = source.Kind, SourceHead = source.SourceHead, FactCount = source.FactCount });
            var progress = await db.Set<ProjectionReplayProgress>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == binding.OperationId && x.Owner == binding.ConsumerOwner &&
                x.GenerationId == binding.GenerationId && x.Phase == phase && x.ExportId == source.ExportId && x.DatasetDigest == digest, ct);
            RequireProgress(progress, binding, source.FactCount, 0, source.FactCount);
            proofs.Add(new { source.ExportId, phase, progress!.Cursor, progress.Scanned, progress.DeliveredEvents, progress.AppliedEffects, progress.ProofDigest });
        }
        var logDigest = Digest(new { DatasetLogHead = row.Head, StartAfter = row.FrozenHead });
        var log = await db.Set<ProjectionReplayProgress>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == binding.OperationId && x.Owner == binding.ConsumerOwner &&
            x.GenerationId == binding.GenerationId && x.Phase == ProjectionReplayPhase.Log && x.DatasetDigest == logDigest, ct);
        RequireProgress(log, binding, row.Head, row.FrozenHead, row.Head - row.FrozenHead);
        proofs.Add(new { Phase = ProjectionReplayPhase.Log, log!.Cursor, log.Scanned, log.DeliveredEvents, log.AppliedEffects, log.ProofDigest });
        return new(binding, log.Cursor, Digest(new { row.BindingDigest, proofs })); // Actual committed exact-range cursor, never the requested watermark by inference.
    }

    private static void RequireProgress(ProjectionReplayProgress? progress, ProjectionDatasetBinding binding, long head, long start, long scanned)
    {
        if (progress is null || progress.TenantId != binding.TenantId || progress.HandlerManifestDigest != binding.ConsumerManifestDigest || progress.DatasetHead != head ||
            progress.StartAfter != start || progress.Cursor != head || progress.Scanned != scanned || progress.GreatestClaim > binding.ClaimNumber || progress.DeliveredEvents < 0 ||
            progress.DeliveredEvents > progress.Scanned || progress.AppliedEffects < 0 || !RebuildProofs.IsDigest(progress.ProofDigest))
            throw new InvalidOperationException("Canonical progress requires every exact sealed stream and exact delta range to be genuinely committed through its end.");
    }
    private async Task<(ProjectionDatasetSeal Row, SealedProjectionDatasetSource[] Sources)> ValidateDataset(ProjectionFactDataset dataset, CancellationToken ct)
    {
        dataset.Validate(); var binding = dataset.Binding;
        await ValidateClaim(binding.OperationId, binding.ConsumerOwner, binding.TenantId, binding.GenerationId, binding.ClaimNumber, ct);
        var row = await db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == binding.DatasetId, ct); ValidateHeader(row); var sources = Sources(row);
        var actual = Dataset(row, sources, binding.ClaimNumber);
        var initial = await InitialDrain(binding.OperationId, binding.ClaimNumber, ct);
        if (row.InitialDrainBindingDigest != (initial?.BindingDigest ?? "") || initial is not null && sources.Any(x => x.DrainedThrough != initial.LogHead || x.SourceHead < initial.LogHead))
            throw new InvalidOperationException("Canonical sources differ from their actual immutable initial all-source drainage proof.");
        if (row.InitialDatasetId != Guid.Empty || row.FinalDrainBindingDigest != "")
        {
            var original = await db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x => x.Id == row.InitialDatasetId, ct);
            Sources(original);
            if (original.InitialDatasetId != Guid.Empty || original.OperationId != row.OperationId || original.TenantId != row.TenantId || original.GenerationId != row.GenerationId || original.ConsumerOwner != row.ConsumerOwner || original.SourceManifestDigest != row.SourceManifestDigest || original.ConsumerManifestDigest != row.ConsumerManifestDigest || original.SourcesJson != row.SourcesJson || original.FrozenHead != row.FrozenHead || original.Head > row.Head)
                throw new InvalidOperationException("Final dataset changed its original immutable source loan.");
            var final = await ProjectionFenceDrainCoordinator.ReadFinalEvidenceAsync(db, services, binding.OperationId, binding.ClaimNumber, ct);
            if (final.BindingDigest != row.FinalDrainBindingDigest || final.LogHead != row.Head) throw new InvalidOperationException("Final dataset head differs from authenticated actual final drainage.");
        }
        if (actual.Binding != binding || actual.FrozenHead != dataset.FrozenHead || !actual.Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).SequenceEqual(dataset.Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal)))
            throw new InvalidOperationException("Canonical caller binding/aliases/contracts do not match the actual immutable root dataset.");
        if (ProjectionReplayCoordinator.ClosedConsumerManifestDigest(services, binding.ConsumerOwner) != binding.ConsumerManifestDigest)
            throw new InvalidOperationException("Consumer handler manifest changed since dataset sealing.");
        var builders = services.GetServices<IOwnerExpectedProjectionBuilder>().Where(x => x.Owner == binding.ConsumerOwner).ToArray();
        if (builders.Length != 1 || !builders[0].SourceContracts.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).SequenceEqual(actual.Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal)))
            throw new InvalidOperationException("Independent owner source manifest changed since dataset sealing.");
        if (row.Head > await LogHead(ct)) throw new InvalidOperationException("Sealed canonical log watermark is missing.");
        foreach (var source in sources)
        {
            var type = contracts.Resolve(source.ContractName);
            if (type.Assembly.GetName().Name != source.Publisher + ".Contracts") throw new InvalidOperationException("Sealed publisher/contract ownership mismatch.");
            var export = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == source.ExportId, ct);
            if (!export.Sealed || export.OperationId != row.OperationId || export.TenantId != row.TenantId || export.GenerationId != row.GenerationId || export.Owner != source.Publisher || export.Kind != source.Kind ||
                export.BindingDigest != source.SnapshotBindingDigest || export.Digest != source.SnapshotDigest || export.SourceHead != source.SourceHead || export.FactCount != source.FactCount || export.ChunkCount != source.ChunkCount)
                throw new InvalidOperationException("Borrowed immutable source snapshot changed after canonical sealing.");
            await frozen.ReadChunkAsync(source.ExportId, row.TenantId, source.Publisher, source.ChunkCount, ct);
            var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == row.TenantId && x.Owner == source.Publisher, ct);
            if (gate.OperationId != row.OperationId || gate.StandbyGeneration != row.GenerationId || !gate.Fenced || gate.GateToken != source.GateToken || gate.DrainedThrough < source.DrainedThrough)
                throw new InvalidOperationException("Borrowed source fence/drain is no longer held for the sealed dataset.");
        }
        return (row, sources);
    }
    private async Task ValidateClaim(Guid operation, string owner, Guid tenant, Guid generation, long claim, CancellationToken ct)
    {
        var op = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == operation, ct);
        var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Owner == owner, ct);
        if (op.TenantId != tenant || op.NewGeneration != generation || gate is null || gate.OperationId != operation || gate.StandbyGeneration != generation || gate.GreatestClaim != claim)
            throw new InvalidOperationException("Canonical evidence has no exact current consumer claim/operation/generation.");
        if (op.Published)
        {
            var pointer = await db.Set<RootTenantProjectionVisibility>().AsNoTracking().SingleAsync(x => x.TenantId == tenant, ct);
            var participants = JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson) ?? throw new InvalidOperationException("Missing published participant manifest.");
            if (pointer.GenerationId != generation || participants.Length == 0) throw new InvalidOperationException("Published canonical evidence is not bound to the actual tenant pointer.");
            foreach (var participant in participants)
            {
                var held = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Owner == participant.Owner, ct);
                if (held.OperationId != operation || held.StandbyGeneration != generation || !held.Fenced || !held.Prepared || held.GateToken == Guid.Empty || held.DrainedThrough < 0 || held.PreparedThrough < 0 || !RebuildProofs.IsDigest(held.PreparedDigest))
                    throw new InvalidOperationException("Published canonical verification requires every participant fence/prepared token still held.");
            }
        }
    }
    private async Task<IDisposable?> ReadonlyScope(ProjectionDatasetBinding binding, CancellationToken ct)
    {
        await ValidateClaim(binding.OperationId, binding.ConsumerOwner, binding.TenantId, binding.GenerationId, binding.ClaimNumber, ct);
        if (runtime.Current is null)
        {
            var operation = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == binding.OperationId, ct);
            if (!operation.Published) return await runtime.EnterDerivedExportAsync(binding.OperationId, binding.ConsumerOwner, binding.ClaimNumber, ct);
            var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == binding.TenantId && x.Owner == binding.ConsumerOwner, ct);
            return await runtime.EnterPostPublicationVerificationAsync(binding.OperationId, binding.ConsumerOwner, binding.ClaimNumber, gate.GateToken, ct);
        }
        var current = runtime.Current;
        if (!current.ReadOnly || !current.FixedGeneration || !current.AllCompanies || current.Owner != binding.ConsumerOwner || current.OperationId != binding.OperationId ||
            current.TenantId != binding.TenantId || current.GenerationId != binding.GenerationId || current.ClaimNumber != binding.ClaimNumber)
            throw new InvalidOperationException("Canonical reads require the exact trusted readonly new-generation/all-company consumer scope.");
        return null;
    }
    private static ProjectionFactDataset Dataset(ProjectionDatasetSeal row, IEnumerable<SealedProjectionDatasetSource> sources, long claim) => new(
        new(row.Id, row.OperationId, row.TenantId, row.GenerationId, row.SourceManifestDigest, row.Head, row.ConsumerOwner, row.ConsumerManifestDigest, claim),
        Array.AsReadOnly(sources.Select(x => new ProjectionSourceContract(x.Publisher, x.ContractName, x.SourceAlias)).Distinct().OrderBy(x => x.SourceAlias, StringComparer.Ordinal).ToArray()), row.FrozenHead);
    private static SealedProjectionDatasetSource[] Sources(ProjectionDatasetSeal row)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(row.SourcesJson) > 1024 * 1024) throw new InvalidOperationException("Oversized root canonical source manifest.");
        var sources = JsonSerializer.Deserialize<SealedProjectionDatasetSource[]>(row.SourcesJson) ?? throw new InvalidOperationException("Missing root canonical source manifest.");
        if (sources.Length is < 1 or > 100 || SourceDigest(row.InitialDrainBindingDigest, sources) != row.SourceManifestDigest) throw new InvalidOperationException("Root canonical source manifest seal differs.");
        return sources;
    }
    private static void ValidateHeader(ProjectionDatasetSeal row)
    {
        if (!row.Sealed || row.BindingDigest != HeaderDigest(row) || row.FrozenHead < 0 || row.Head < row.FrozenHead || row.CreationClaim < 1 ||
            !RebuildProofs.IsDigest(row.ConsumerManifestDigest) || !RebuildProofs.IsDigest(row.SourceManifestDigest)) throw new InvalidOperationException("Immutable canonical dataset header seal differs.");
        _ = Sources(row);
    }
    private static string HeaderDigest(ProjectionDatasetSeal row) => Digest(new { row.Id, row.OperationId, row.TenantId, row.GenerationId, row.ConsumerOwner,
        row.ConsumerManifestDigest, row.SourceManifestDigest, row.InitialDrainBindingDigest, row.InitialDatasetId, row.FinalDrainBindingDigest, row.SourcesJson, row.FrozenHead, row.Head, row.CreationClaim });
    private static string SourceDigest(string initial, SealedProjectionDatasetSource[] sources) => Digest(new { InitialDrainBindingDigest = initial, Sources = sources });
    private async Task<ProjectionFenceDrainEvidence?> InitialDrain(Guid operationId, long claim, CancellationToken ct)
    {
        var operation = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == operationId, ct);
        var participants = JsonSerializer.Deserialize<ProjectionParticipant[]>(operation.ParticipantsJson) ?? throw new InvalidOperationException("Missing source participant manifest.");
        var universal = participants.Select(x => x.Owner).ToHashSet(StringComparer.Ordinal).SetEquals(SetupComposition.Owners);
        if (!universal) return null; // Explicit finite TEST-OWNED/subset operation; never universal owner acceptance.
        return await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(db, services, operationId, claim, ct);
    }
    private async Task<long> LogHead(CancellationToken ct) => await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
    private static string Digest<T>(T value) => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(value));
    private static string PayloadDigest<T>(T actual) => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(actual, actual!.GetType()));
    private T Decode<T>(byte[] bytes, Guid tenant, Guid company, Guid eventId) where T : class
    {
        using var json = Json(bytes);
        if (GuidField(json.RootElement, "TenantId") != tenant || GuidField(json.RootElement, "CompanyId", true) != company || GuidField(json.RootElement, "EventId") != eventId)
            throw new InvalidOperationException("Typed sealed fact identity/scope differs.");
        var actual = Deserialize.MakeGenericMethod(typeof(T)).Invoke(serializer, [bytes]) as T ?? throw new InvalidOperationException("Invalid closed typed fact.");
        if (actual is not IIntegrationEvent message || message.EventId != eventId || actual.GetType().GetProperty("TenantId")?.GetValue(actual) is not Guid actualTenant || actualTenant != tenant ||
            (actual.GetType().GetProperty("CompanyId")?.GetValue(actual) is Guid actualCompany ? actualCompany : Guid.Empty) != company) throw new InvalidOperationException("Actual package contract differs from its sealed event identity/scope.");
        return actual;
    }
    private static JsonDocument Json(byte[] bytes)
    {
        if (bytes.Length is < 1 or > ProjectionReplayCoordinator.MaximumPayloadBytes) throw new InvalidOperationException("Compressed canonical payload exceeds bound.");
        using var input = new MemoryStream(bytes, false); using var gzip = new GZipStream(input, CompressionMode.Decompress); using var output = new MemoryStream(); var buffer = new byte[8192]; int read;
        while ((read = gzip.Read(buffer)) != 0) { if (output.Length + read > ProjectionReplayCoordinator.MaximumPayloadBytes) throw new InvalidOperationException("Expanded canonical payload exceeds bound."); output.Write(buffer, 0, read); }
        return JsonDocument.Parse(output.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
    }
    private static Guid GuidField(JsonElement value, string name, bool optional = false)
    {
        var fields = value.EnumerateObject().Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray(); if (optional && fields.Length == 0) return Guid.Empty;
        if (fields.Length != 1 || fields[0].Value.ValueKind != JsonValueKind.String || !fields[0].Value.TryGetGuid(out var id) || !optional && id == Guid.Empty) throw new InvalidOperationException("Ambiguous/missing canonical fact scope."); return id;
    }
}

/// <summary>Explicit per-consumer adapter only; absent owner expected/actual implementations remain unsupported.</summary>
public sealed class SealedProjectionGenerationVerifier(string owner, ProjectionDatasetCoordinator coordinator,
    ProjectionEpochRuntime runtime, IServiceProvider services) : IProjectionGenerationVerifier
{
    public string Owner => owner;
    public async Task<ProjectionOwnerVerification> VerifyAsync(Guid tenantId, Guid generationId, CancellationToken ct)
    {
        var scope = runtime.Current;
        if (scope is null || !scope.ReadOnly || !scope.FixedGeneration || !scope.AllCompanies || scope.Owner != Owner || scope.TenantId != tenantId || scope.GenerationId != generationId)
            throw new InvalidOperationException("Sealed verification requires the trusted current operation readonly standby binding.");
        var builders = services.GetServices<IOwnerExpectedProjectionBuilder>().Where(x => x.Owner == Owner).ToArray();
        var readers = services.GetServices<IOwnerActualProjectionReader>().Where(x => x.Owner == Owner).ToArray();
        if (builders.Length != 1 || readers.Length != 1) throw new InvalidOperationException("MissingOrAmbiguousIndependentOwnerCanonicalEvidence");
        var dataset = await coordinator.SelectedDatasetAsync(scope.OperationId, Owner, tenantId, generationId, scope.ClaimNumber, ct);
        var progress = await coordinator.ReadAsync(dataset.Binding, ct);
        var expected = await builders[0].BuildAsync(dataset, ct); var actual = await readers[0].ReadAsync(dataset.Binding, ct);
        if (expected.Binding != dataset.Binding || actual.Binding != dataset.Binding || expected.RowCount != actual.RowCount || expected.Digest != actual.Digest || progress.AppliedThrough != dataset.Binding.Head)
            throw new InvalidOperationException("Independent expected and actual canonical rows/progress differ.");
        return new(progress.AppliedThrough, actual.RowCount, actual.Digest);
    }
}
