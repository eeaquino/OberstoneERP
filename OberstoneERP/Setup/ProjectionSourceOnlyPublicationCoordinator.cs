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

public enum SourceOnlyPublicationPhase { Prepared, Final }
public sealed class SourceOnlyPublicationEvidence
{
    public Guid OperationId { get; set; }
    public string Owner { get; set; } = "";
    public SourceOnlyPublicationPhase Phase { get; set; }
    public Guid TenantId { get; set; }
    public Guid NewGeneration { get; set; }
    public Guid GateToken { get; set; }
    public Guid ExportId { get; set; }
    public string ExportBindingDigest { get; set; } = "";
    public string SourceManifestDigest { get; set; } = "";
    public string InitialDrainProofDigest { get; set; } = "";
    public string PhaseDrainProofDigest { get; set; } = "";
    public long CapturedSourceHead { get; set; }
    public long SourceFactCount { get; set; }
    public long RequiredHead { get; set; }
    public long CoveredThrough { get; set; }
    public long CreationClaim { get; set; }
    public long ExpectedProjectionRows { get; set; }
    public long ActualProjectionRows { get; set; }
    public string EmptyProjectionPolicyDigest { get; set; } = "";
    public long RecordedUtcTicks { get; set; }
    public string ProofDigest { get; set; } = "";
}
public static class SourceOnlyPublicationModel
{
    public static ModelBuilder AddSourceOnlyPublicationEntities(this ModelBuilder model)
    {
        model.Entity<SourceOnlyPublicationEvidence>(b =>
        {
            b.ToTable("__Setup_SourceOnlyPublicationEvidence"); b.HasKey(x => new { x.OperationId, x.Owner, x.Phase });
            b.Property(x => x.OperationId).ValueGeneratedNever(); b.Property(x => x.Owner).HasMaxLength(120);
            b.Property(x => x.ExportBindingDigest).HasMaxLength(64); b.Property(x => x.SourceManifestDigest).HasMaxLength(64);
            b.Property(x => x.InitialDrainProofDigest).HasMaxLength(64); b.Property(x => x.PhaseDrainProofDigest).HasMaxLength(64);
            b.Property(x => x.EmptyProjectionPolicyDigest).HasMaxLength(64); b.Property(x => x.ProofDigest).HasMaxLength(64);
            b.HasIndex(x => new { x.TenantId, x.NewGeneration });
        });
        return model;
    }
    public static IServiceCollection AddSourceOnlyPublicationInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<ProjectionSourceOnlyPublicationCoordinator>();
        services.TryAddScoped<IProjectionRebuildSourceOnlyFinalEvidenceReader, ProjectionSourceOnlyPublicationFinalEvidenceReader>();
        return services;
    }
}

/// <summary>ROOT-only adapter borrowing genuine immutable source policy on the finalizer's SAME live Serializable transaction.</summary>
public sealed class ProjectionSourceOnlyPublicationFinalEvidenceReader : IProjectionRebuildSourceOnlyFinalEvidenceReader
{
    public async Task<SourceOnlyPublicationEvidence> ReadAsync(OberstoneDbContext db, IServiceProvider sameScopedServices,
        ProjectionRebuildWorkerLease lease, long fixedFinalHead, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(lease);
        if (!ReferenceEquals(db, sameScopedServices.GetRequiredService<OberstoneDbContext>()))
            throw new InvalidOperationException("SourceOnlyFinalReaderSameScopedRootContextRequired");
        var guard = sameScopedServices.GetRequiredService<IProjectionRebuildLeaseGuard>();
        await guard.AssertAsync(db, lease, ct);
        var proof = await ProjectionSourceOnlyPublicationCoordinator.ReadAuthenticatedEvidenceAsync(db, sameScopedServices,
            lease.OperationId, lease.ClaimNumber, SourceOnlyPublicationPhase.Final, fixedFinalHead, ct);
        if (proof.OperationId != lease.OperationId || proof.TenantId != lease.TenantId || proof.NewGeneration != lease.NewGeneration)
            throw new InvalidOperationException("SourceOnlyFinalReaderLeaseIdentityMismatch");
        await guard.AssertAsync(db, lease, ct);
        return proof;
    }
}

/// <summary>Genuine Finance.Common source publication policy, not an empty consumer replay/verifier.
/// Only ROOT infrastructure metadata changes; no master/history/outbox/offset/projection mutation occurs.</summary>
public sealed class ProjectionSourceOnlyPublicationCoordinator(IServiceScopeFactory scopes)
{
    public const string Owner = "Finance.Common";
    public async Task<SourceOnlyPublicationEvidence> PrepareAsync(Guid operationId, long claim, Guid exportId,
        long requiredHead, CancellationToken ct = default, ProjectionRebuildWorkerLease? lease = null)
    {
        ValidateRequest(operationId, claim, exportId, requiredHead);
        // Never manufacture the missing pre-freeze initial barrier after an export has already been supplied.
        await using (var initialScope = scopes.CreateAsyncScope())
        {
            var sp = initialScope.ServiceProvider; var db = sp.GetRequiredService<OberstoneDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await ProjectionFenceDrainCoordinator.AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(db, sp, operationId, claim, ct);
            await ProjectionFenceDrainCoordinator.AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            await tx.CommitAsync(ct);
        }
        var barrier = await new ProjectionFenceDrainCoordinator(scopes).FenceAllAndDrainAsync(operationId, claim, ct, lease);
        if (barrier.State != ProjectionFenceDrainState.Drained || barrier.Evidence is null)
            throw new InvalidOperationException("WaitingOutbox");
        return await Verify(operationId, claim, exportId, requiredHead, SourceOnlyPublicationPhase.Prepared, ct, lease);
    }
    public async Task<SourceOnlyPublicationEvidence> VerifyFinalAsync(Guid operationId, long claim, Guid exportId,
        long requiredFinalHead, CancellationToken ct = default, ProjectionRebuildWorkerLease? lease = null)
    {
        ValidateRequest(operationId, claim, exportId, requiredFinalHead);
        return await Verify(operationId, claim, exportId, requiredFinalHead, SourceOnlyPublicationPhase.Final, ct, lease);
    }
    private async Task<SourceOnlyPublicationEvidence> Verify(Guid operationId, long claim, Guid exportId,
        long requiredHead, SourceOnlyPublicationPhase phase, CancellationToken ct, ProjectionRebuildWorkerLease? lease)
    {
        await using var scope = scopes.CreateAsyncScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OberstoneDbContext>(); var runtime = sp.GetRequiredService<ProjectionEpochRuntime>();
        if (!ReferenceEquals(db, runtime.Context) || db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("A fresh independent actual ROOT scope is required.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await ProjectionFenceDrainCoordinator.AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
        var op = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == operationId, ct);
        var participants = ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray();
        if (op.TenantId == Guid.Empty || op.NewGeneration == Guid.Empty || op.NewGeneration == ProjectionGenerations.Legacy ||
            !JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson)!.OrderBy(x => x.Owner, StringComparer.Ordinal).SequenceEqual(participants))
            throw new InvalidOperationException("Source publication requires the authenticated ALL twelve independent participant manifest.");
        var participant = participants.Single(x => x.Owner == Owner);
        if (!participant.SourceOnly || participant.ProjectionHandlerCount != 0 ||
            sp.GetServices<ProjectionHandlerRegistration>().Any(x => x.Owner == Owner && x.Role == RebuildHandlerRole.Projection))
            throw new InvalidOperationException("Finance.Common source-only policy requires genuinely ZERO closed projection roles.");
        var exporter = sp.GetServices<IFrozenReferenceExporter>().Single(x => x.Owner == Owner);
        var registry = sp.GetRequiredService<FrozenContractRegistry>();
        if (exporter.ContractTypes.Count == 0 || exporter.ContractTypes.Any(t => !registry.Contains(t) || t.Assembly.GetName().Name != Owner + ".Contracts") ||
            participant.ManifestHash != ProjectionFenceDrainCoordinator.SourceOnlyParticipantManifestDigest(sp, Owner))
            throw new InvalidOperationException("Source-only participant must bind its actual closed publisher assembly export contracts.");
        var gates = new List<ProjectionFencedSource>();
        foreach (var p in participants)
        {
            var query = db.Set<ProjectionModuleEpoch>().Where(x => x.TenantId == op.TenantId && x.Owner == p.Owner);
            await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Version, x => x.Version), ct);
            var gate = await query.AsNoTracking().SingleAsync(ct);
            if (gate.OperationId != operationId || gate.StandbyGeneration != op.NewGeneration ||
                ((phase == SourceOnlyPublicationPhase.Prepared || p.Owner == Owner) && gate.GreatestClaim != claim) ||
                !gate.Fenced || gate.GateToken == Guid.Empty || gate.DrainedThrough < 0)
                throw new InvalidOperationException("Every actual participant must retain its greatest-claim source fence and genuine initial drain.");
            if (phase == SourceOnlyPublicationPhase.Final && (!gate.Prepared || gate.PreparedThrough < 0 || !RebuildProofs.IsDigest(gate.PreparedDigest)))
                throw new InvalidOperationException("Final source publication requires every actual published participant to remain genuinely prepared and fenced.");
            gates.Add(new(p.Owner, p.ManifestHash, gate.GateToken));
        }
        var initial = await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(db, sp, operationId, claim, ct);
        if (requiredHead < initial.LogHead) throw new InvalidOperationException("Source publication watermark precedes the genuine initial drain.");
        ProjectionFenceDrainEvidence phaseDrain = initial;
        if (phase == SourceOnlyPublicationPhase.Final)
        {
            if (!op.Published || await runtime.CurrentGenerationAsync(op.TenantId, ct) != op.NewGeneration)
                throw new InvalidOperationException("Final source-only policy requires the actual published single tenant pointer.");
            phaseDrain = await ProjectionFenceDrainCoordinator.ReadFinalEvidenceAsync(db, sp, operationId, claim, ct);
            if (phaseDrain.LogHead != requiredHead) throw new InvalidOperationException("Final source-only coverage requires the fixed actual final all-source drain head.");
        }
        else if (op.Published) throw new InvalidOperationException("Source-only preparation cannot invent another prepared epoch after publication.");
        var frozen = sp.GetRequiredService<FrozenExportCoordinator>();
        var export = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == exportId, ct);
        if (!export.Sealed || export.Kind != ProjectionImportKind.AuthoritativeFrozen || export.Owner != Owner ||
            export.OperationId != operationId || export.TenantId != op.TenantId || export.GenerationId != op.NewGeneration ||
            export.ClaimNumber < 1 || export.ClaimNumber > claim || export.SourceHead < initial.LogHead ||
            export.FactCount is < 0 or > 100000 || export.ChunkCount is < 0 or > 100000)
            throw new InvalidOperationException("Source-only policy requires the genuine immutable authoritative publisher export captured AFTER initial drain.");
        // Authenticate even a genuinely EMPTY export against durable fact/chunk metadata; a forged zero
        // count header must never hide existing source rows. Bound scans before loading any payload.
        await ValidateExportCounts(db, export, ct);
        // Actual ROOT seal validator verifies the complete header/hash and every bounded chunk/fact body.
        await frozen.ReadChunkAsync(exportId, op.TenantId, Owner, export.ChunkCount, ct);
        long count = 0;
        for (long number = 0; number < export.ChunkCount; number++)
        {
            ct.ThrowIfCancellationRequested(); var chunk = await frozen.ReadChunkAsync(exportId, op.TenantId, Owner, number, ct);
            foreach (var fact in chunk.Facts)
            {
                var type = registry.Resolve(fact.ContractName);
                if (!exporter.ContractTypes.Contains(type) || type.Assembly.GetName().Name != Owner + ".Contracts" || fact.SourceVersion < 1)
                    throw new InvalidOperationException("Sealed source fact is outside the actual Finance.Common publisher contract/source-version manifest.");
                ValidateFact(sp.GetRequiredService<IEventSerializer>(), type, fact, op.TenantId);
                count++;
            }
        }
        if (count != export.FactCount) throw new InvalidOperationException("Source-only export chunk/fact coverage differs from its genuine seal.");
        await NoPending(db, exporter, op.TenantId, ct);
        var gateToken = gates.Single(x => x.Owner == Owner).GateToken;
        var policy = Digest(new { Owner, ParticipantManifestDigest = participant.ManifestHash, ProjectionRoles = Array.Empty<string>() });
        var saved = await db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == operationId && x.Owner == Owner && x.Phase == phase, ct);
        var localGate = await db.Set<ProjectionModuleEpoch>().SingleAsync(x => x.TenantId == op.TenantId && x.Owner == Owner, ct);
        if (phase == SourceOnlyPublicationPhase.Final)
        {
            var prepared = await db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operationId && x.Owner == Owner && x.Phase == SourceOnlyPublicationPhase.Prepared, ct);
            ValidateSaved(prepared, op, export, initial, initial, gateToken, policy, participant.ManifestHash, prepared.RequiredHead, claim);
            if (!localGate.Prepared || localGate.PreparedDigest != policy || localGate.PreparedThrough < prepared.CoveredThrough || localGate.DrainedThrough < prepared.CoveredThrough)
                throw new InvalidOperationException("Final source publication cannot replace the genuine original prepared policy.");
        }
        if (saved is not null)
        {
            ValidateSaved(saved, op, export, initial, phaseDrain, gateToken, policy, participant.ManifestHash, requiredHead, claim);
            if (!localGate.Prepared || localGate.PreparedDigest != policy || (phase == SourceOnlyPublicationPhase.Prepared &&
                (localGate.PreparedThrough < saved.CoveredThrough || localGate.DrainedThrough < saved.CoveredThrough)))
                throw new InvalidOperationException("Authenticated source-only prepared metadata diverged from its durable publication policy.");
            await ProjectionFenceDrainCoordinator.AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
            await tx.CommitAsync(ct); return saved;
        }
        long coverage;
        if (phase == SourceOnlyPublicationPhase.Prepared)
        {
            coverage = lease is null ? await frozen.DrainAsync(operationId, Owner, claim, gateToken, op.TenantId, ct) :
                await frozen.GuardedDrainAsync(operationId, Owner, claim, gateToken, op.TenantId, lease, ct); // Actual source publication, not a requiredHead copied into consumer progress.
            await db.Entry(localGate).ReloadAsync(ct);
            if (localGate.DrainedThrough != coverage || coverage < requiredHead)
                throw new InvalidOperationException("Required cutover watermark exceeds the actual captured source publication/drain coverage.");
        }
        else coverage = phaseDrain.LogHead; // Genuine fixed final all-source drain evidence, not a consumer replay cursor.
        var evidence = new SourceOnlyPublicationEvidence { OperationId = operationId, Owner = Owner, Phase = phase,
            TenantId = op.TenantId, NewGeneration = op.NewGeneration, GateToken = gateToken, ExportId = exportId,
            ExportBindingDigest = export.BindingDigest, SourceManifestDigest = participant.ManifestHash,
            InitialDrainProofDigest = initial.BindingDigest, PhaseDrainProofDigest = phaseDrain.BindingDigest,
            CapturedSourceHead = export.SourceHead, SourceFactCount = export.FactCount, RequiredHead = requiredHead,
            CoveredThrough = coverage, CreationClaim = claim, ExpectedProjectionRows = 0, ActualProjectionRows = 0,
            EmptyProjectionPolicyDigest = policy, RecordedUtcTicks = DateTime.UtcNow.Ticks };
        evidence.ProofDigest = HeaderDigest(evidence); db.Add(evidence); await db.SaveChangesAsync(ct);
        if (phase == SourceOnlyPublicationPhase.Prepared)
        {
            // Explicit trusted SOURCE publication policy. Do NOT install a dummy consumer/verifier or empty log batch.
            localGate.Prepared = true; localGate.PreparedThrough = coverage; localGate.PreparedDigest = policy; localGate.Version++;
            await db.SaveChangesAsync(ct);
        }
        await ProjectionFenceDrainCoordinator.AssertWorkerLeaseAsync(db, sp, operationId, claim, lease, ct);
        await tx.CommitAsync(ct); return evidence;
    }
    /// <summary>Readonly authentication of EXISTING source-only policy on the caller's actual ROOT scope.
    /// No new scope, gate no-op updates, SaveChanges, GetOrCreate, source drain or consumer progress is performed.</summary>
    public static async Task<SourceOnlyPublicationEvidence> ReadAuthenticatedEvidenceAsync(OberstoneDbContext db,
        IServiceProvider sp, Guid operationId, long currentClaim, SourceOnlyPublicationPhase phase, long requiredHead,
        CancellationToken ct = default)
    {
        if (operationId == Guid.Empty || currentClaim < 1 || requiredHead < 0 || !Enum.IsDefined(phase) ||
            !ReferenceEquals(db, sp.GetRequiredService<ProjectionEpochRuntime>().Context))
            throw new InvalidOperationException("Readonly source-only authentication requires the actual scoped ROOT identity.");
        var saved = await db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleAsync(x =>
            x.OperationId == operationId && x.Owner == Owner && x.Phase == phase, ct);
        var op = await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleAsync(x => x.Id == operationId, ct);
        var participants = ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray();
        if (!JsonSerializer.Deserialize<ProjectionParticipant[]>(op.ParticipantsJson)!.OrderBy(x => x.Owner, StringComparer.Ordinal).SequenceEqual(participants))
            throw new InvalidOperationException("Readonly source policy requires the actual ALL twelve participant manifest.");
        var participant = participants.Single(x => x.Owner == Owner);
        if (!participant.SourceOnly || participant.ProjectionHandlerCount != 0 ||
            sp.GetServices<ProjectionHandlerRegistration>().Any(x => x.Owner == Owner && x.Role == RebuildHandlerRole.Projection) ||
            participant.ManifestHash != ProjectionFenceDrainCoordinator.SourceOnlyParticipantManifestDigest(sp, Owner))
            throw new InvalidOperationException("Readonly source policy cannot authenticate a fabricated empty consumer role.");
        var initial = await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(db, sp, operationId, currentClaim, ct);
        var phaseDrain = phase == SourceOnlyPublicationPhase.Final
            ? await ProjectionFenceDrainCoordinator.ReadFinalEvidenceAsync(db, sp, operationId, currentClaim, ct) : initial;
        if (requiredHead < initial.LogHead || (phase == SourceOnlyPublicationPhase.Final && phaseDrain.LogHead != requiredHead))
            throw new InvalidOperationException("Readonly source policy watermark differs from genuine fixed source drainage.");
        var exporter = sp.GetServices<IFrozenReferenceExporter>().Single(x => x.Owner == Owner);
        var registry = sp.GetRequiredService<FrozenContractRegistry>();
        var frozen = sp.GetRequiredService<FrozenExportCoordinator>();
        var export = await db.Set<FrozenExportState>().AsNoTracking().SingleAsync(x => x.Id == saved.ExportId, ct);
        if (!export.Sealed || export.Kind != ProjectionImportKind.AuthoritativeFrozen || export.Owner != Owner ||
            export.OperationId != operationId || export.TenantId != op.TenantId || export.GenerationId != op.NewGeneration ||
            export.ClaimNumber < 1 || export.ClaimNumber > currentClaim || export.SourceHead < initial.LogHead ||
            export.FactCount is < 0 or > 100000 || export.ChunkCount is < 0 or > 100000)
            throw new InvalidOperationException("Readonly source policy requires its original genuine authoritative sealed export.");
        await ValidateExportCounts(db, export, ct);
        await frozen.ReadChunkAsync(export.Id, op.TenantId, Owner, export.ChunkCount, ct);
        long count = 0;
        for (long number = 0; number < export.ChunkCount; number++)
        {
            ct.ThrowIfCancellationRequested();
            var chunk = await frozen.ReadChunkAsync(export.Id, op.TenantId, Owner, number, ct);
            foreach (var fact in chunk.Facts)
            {
                var type = registry.Resolve(fact.ContractName);
                if (!exporter.ContractTypes.Contains(type) || type.Assembly.GetName().Name != Owner + ".Contracts" || fact.SourceVersion < 1)
                    throw new InvalidOperationException("Readonly source policy found a foreign/unversioned frozen fact.");
                ValidateFact(sp.GetRequiredService<IEventSerializer>(), type, fact, op.TenantId); count++;
            }
        }
        if (count != export.FactCount) throw new InvalidOperationException("Readonly source policy seal/fact coverage differs.");
        await NoPending(db, exporter, op.TenantId, ct);
        var gate = await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x => x.TenantId == op.TenantId && x.Owner == Owner, ct);
        var policy = Digest(new { Owner, ParticipantManifestDigest = participant.ManifestHash, ProjectionRoles = Array.Empty<string>() });
        ValidateSaved(saved, op, export, initial, phaseDrain, gate.GateToken, policy, participant.ManifestHash, requiredHead, currentClaim);
        if (!gate.Prepared || gate.PreparedDigest != policy || gate.PreparedThrough < 0 || gate.DrainedThrough < saved.CoveredThrough ||
            (phase == SourceOnlyPublicationPhase.Prepared && gate.PreparedThrough < saved.CoveredThrough))
            throw new InvalidOperationException("Readonly source policy differs from actual retained prepared/source-drain metadata.");
        if (phase == SourceOnlyPublicationPhase.Final)
        {
            var prepared = await db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleAsync(x =>
                x.OperationId == operationId && x.Owner == Owner && x.Phase == SourceOnlyPublicationPhase.Prepared, ct);
            ValidateSaved(prepared, op, export, initial, initial, gate.GateToken, policy, participant.ManifestHash, prepared.RequiredHead, currentClaim);
            if (gate.PreparedThrough < prepared.CoveredThrough || saved.CoveredThrough != phaseDrain.LogHead)
                throw new InvalidOperationException("Final readonly source policy cannot replace its authentic original preparation.");
            if (await db.Set<ProjectionModuleEpoch>().AsNoTracking().AnyAsync(x => x.TenantId == op.TenantId && x.OperationId == operationId &&
                (!x.Prepared || x.PreparedThrough < 0 || x.DrainedThrough != phaseDrain.LogHead), ct))
                throw new InvalidOperationException("Final readonly source policy requires every actual prepared source drain at the fixed final head.");
        }
        return saved;
    }

    private static async Task ValidateExportCounts(OberstoneDbContext db, FrozenExportState export, CancellationToken ct)
    {
        if (await db.Set<FrozenExportFact>().AsNoTracking().Where(x => x.ExportId == export.Id).Select(x => x.Ordinal).Take(100001).CountAsync(ct) != export.FactCount ||
            await db.Set<FrozenExportChunk>().AsNoTracking().Where(x => x.ExportId == export.Id).Select(x => x.Number).Take(100001).CountAsync(ct) != export.ChunkCount)
            throw new InvalidOperationException("Source-only authoritative seal cannot hide existing durable facts/chunks behind an empty/count-only header.");
    }
    private static void ValidateFact(IEventSerializer serializer, Type type, FrozenExportFact fact, Guid tenant)
    {
        var decoder = typeof(IEventSerializer).GetMethods().Single(x => x.Name == "DeserializePayload" && x.IsGenericMethodDefinition);
        var actual = decoder.MakeGenericMethod(type).Invoke(serializer, [fact.Payload]) as IIntegrationEvent;
        if (actual is null || actual.EventId != fact.EventId || actual.Timestamp == default ||
            type.GetProperty("TenantId")?.GetValue(actual) is not Guid sourceTenant || sourceTenant != tenant ||
            type.GetProperty("CompanyId")?.GetValue(actual) is not Guid company || company != fact.CompanyId ||
            type.GetProperty("Id")?.GetValue(actual) is not Guid id || id == Guid.Empty ||
            type.GetProperty("Version")?.GetValue(actual) is not long version || version != fact.SourceVersion ||
            type.GetProperty("Kind")?.GetValue(actual) is not string kind || kind is not ("Tenant" or "Currency" or "Company" or "Site") ||
            fact.SourceKey != $"{kind}/{id:N}" || ((kind is "Tenant" or "Currency") ? company != Guid.Empty : company == Guid.Empty) ||
            (kind == "Tenant" && id != tenant) || (kind == "Company" && id != company))
            throw new InvalidOperationException("Actual sealed Finance.Common source contract identity/version/audit/facet differs from its genuine frozen body.");
    }
    private static void ValidateSaved(SourceOnlyPublicationEvidence saved, ProjectionEpochOperation op, FrozenExportState export,
        ProjectionFenceDrainEvidence initial, ProjectionFenceDrainEvidence phaseDrain, Guid token, string policy, string publisher, long required, long claim)
    {
        if (saved.TenantId != op.TenantId || saved.NewGeneration != op.NewGeneration || saved.GateToken != token || saved.ExportId != export.Id ||
            saved.ExportBindingDigest != export.BindingDigest || saved.SourceManifestDigest != publisher || saved.InitialDrainProofDigest != initial.BindingDigest ||
            saved.PhaseDrainProofDigest != phaseDrain.BindingDigest || saved.CapturedSourceHead != export.SourceHead || saved.SourceFactCount != export.FactCount ||
            saved.RequiredHead != required || saved.CoveredThrough < required || saved.CreationClaim < 1 || saved.CreationClaim > claim ||
            saved.ExpectedProjectionRows != 0 || saved.ActualProjectionRows != 0 || saved.EmptyProjectionPolicyDigest != policy || saved.ProofDigest != HeaderDigest(saved))
            throw new InvalidOperationException("Immutable authenticated source-only publication proof is stale, altered or conflicting.");
    }
    private static string HeaderDigest(SourceOnlyPublicationEvidence x) => Digest(new { x.OperationId, x.Owner, x.Phase, x.TenantId, x.NewGeneration,
        x.GateToken, x.ExportId, x.ExportBindingDigest, x.SourceManifestDigest, x.InitialDrainProofDigest, x.PhaseDrainProofDigest,
        x.CapturedSourceHead, x.SourceFactCount, x.RequiredHead, x.CoveredThrough, x.CreationClaim, x.ExpectedProjectionRows,
        x.ActualProjectionRows, x.EmptyProjectionPolicyDigest, x.RecordedUtcTicks });
    private static string Digest<T>(T value) => RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(value));
    private static void ValidateRequest(Guid operation, long claim, Guid export, long required)
    { if (operation == Guid.Empty || export == Guid.Empty || claim < 1 || required < 0) throw new InvalidOperationException("Invalid bounded source-only publication request."); }
    private static async Task NoPending(OberstoneDbContext db, IFrozenReferenceExporter exporter, Guid tenant, CancellationToken ct)
    {
        var names = exporter.ContractTypes.SelectMany(t => new[] { t.FullName!, t.AssemblyQualifiedName!, t.FullName + ", " + t.Assembly.GetName().Name }).ToHashSet(StringComparer.Ordinal);
        var query = db.Set<OutboxMessage>().AsNoTracking().Where(x => !x.IsPublished || x.LeaseOwner != null || x.LeaseExpiresAt != null);
        var metadata = await query.OrderBy(x => x.Id).Select(x => new { x.Id, x.TypeName, Bytes = x.Payload.Length }).Take(1001).ToArrayAsync(ct);
        if (metadata.Length > 1000) throw new InvalidOperationException("SourceOnlyDrainScanLimitExceeded");
        foreach (var row in metadata)
        {
            ct.ThrowIfCancellationRequested();
            if (row.Bytes is < 1 or > 1024 * 1024) throw new InvalidOperationException("SourceOnlyOutboxPayloadBoundExceeded");
            var payload = await query.Where(x => x.Id == row.Id).Select(x => x.Payload).SingleAsync(ct);
            using var input = new MemoryStream(payload, false); using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream(); var buffer = new byte[8192]; int bytes;
            while ((bytes = gzip.Read(buffer)) != 0) { if (output.Length + bytes > 1024 * 1024) throw new InvalidOperationException("SourceOnlyExpandedPayloadBoundExceeded"); output.Write(buffer, 0, bytes); }
            using var json = JsonDocument.Parse(output.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
            if (json.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("UnknownSourceOnlyOutboxTenant");
            var fields = json.RootElement.EnumerateObject().Where(x => x.Name.Equals("TenantId", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (fields.Length != 1 || fields[0].Value.ValueKind != JsonValueKind.String || !fields[0].Value.TryGetGuid(out var actualTenant) || actualTenant == Guid.Empty)
                throw new InvalidOperationException("UnknownSourceOnlyOutboxTenant");
            if (actualTenant == tenant) throw new InvalidOperationException(names.Contains(row.TypeName ?? "") ? "WaitingSourceOutbox" : "UnknownRelevantSourceOutbox");
        }
    }
}
