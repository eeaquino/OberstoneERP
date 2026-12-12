using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using FastEndpoints;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed class ProjectionRebuildOperation
{
    public Guid Id { get; set; }
    public Guid Generation { get; set; }
    public Guid TenantId { get; set; }
    public Guid RequestedCompanyId { get; set; }
    public Guid RequestedUserId { get; set; }
    public RebuildMode Mode { get; set; }
    public string State { get; set; } = "Pending";
    public RebuildStage Stage { get; set; }
    public long InitialHead { get; set; }
    public long CutoverHead { get; set; }
    public long FinalHead { get; set; }
    public long Version { get; set; } = 1;
    public long CreatedUtcTicks { get; set; }
    public long UpdatedUtcTicks { get; set; }
    public long LeaseUntilUtcTicks { get; set; }
    public Guid? LeaseOwner { get; set; }
    public long ClaimNumber { get; set; }
    public bool CancellationRequested { get; set; }
    public string? SafeErrorCode { get; set; }
}

/// <summary>ROOT append-only audit. Public endpoints never accept audit or evidence rows.</summary>
public sealed class ProjectionRebuildAudit
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public long OperationVersion { get; set; }
    public long RecordedUtcTicks { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string Stage { get; set; } = "";
    public string SafeCode { get; set; } = "";
    public string TraceId { get; set; } = "";
    public string IdempotencyKeyDigest { get; set; } = "";
}

public sealed class ProjectionRebuildOwnerCursor
{
    public Guid OperationId { get; set; }
    public string Owner { get; set; } = "";
    public string ManifestHash { get; set; } = "";
    public string ManifestJson { get; set; } = "";
    public Guid OldEpoch { get; set; }
    public RebuildStage Stage { get; set; }
    public long Cursor { get; set; }
    public bool StageComplete { get; set; }
    public string SafeMissingCapability { get; set; } = "OwnerHookNotRegistered";
}

public sealed class ProjectionRebuildOwnerEvidence
{
    public Guid OperationId { get; set; }
    public string Owner { get; set; } = "";
    public RebuildStage Stage { get; set; }
    public string CanonicalProof { get; set; } = "";
    public string ProofDigest { get; set; } = "";
    public long RecordedUtcTicks { get; set; }
}

/// <summary>Persistent tenant mutex, not a business entity or a global consumer watermark.</summary>
public sealed class ProjectionRebuildTenantGate
{
    public Guid TenantId { get; set; }
    public Guid? ActiveOperationId { get; set; }
    public long Version { get; set; } = 1;
}

public static class ProjectionRebuildRegistration
{
    public static ModelBuilder AddProjectionRebuildModel(this ModelBuilder model)
    {
        var operation = model.Entity<ProjectionRebuildOperation>();
        operation.ToTable("__Setup_ProjectionRebuildOperation");
        operation.HasKey(x => x.Id);
        operation.Property(x => x.Id).ValueGeneratedNever();
        operation.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
        operation.Property(x => x.State).HasMaxLength(32).IsRequired();
        operation.Property(x => x.SafeErrorCode).HasMaxLength(128);
        operation.HasIndex(x => new { x.TenantId, x.CreatedUtcTicks, x.Id });
        var audit = model.Entity<ProjectionRebuildAudit>();
        audit.ToTable("__Setup_ProjectionRebuildAudit");
        audit.HasKey(x => x.Id);
        audit.Property(x => x.Id).ValueGeneratedNever();
        audit.Property(x => x.Action).HasMaxLength(64).IsRequired();
        audit.Property(x => x.Stage).HasMaxLength(32).IsRequired();
        audit.Property(x => x.SafeCode).HasMaxLength(128).IsRequired();
        audit.Property(x => x.TraceId).HasMaxLength(256).IsRequired();
        audit.Property(x => x.IdempotencyKeyDigest).HasMaxLength(64).IsRequired();
        audit.HasIndex(x => new { x.OperationId, x.OperationVersion });
        var owner = model.Entity<ProjectionRebuildOwnerCursor>();
        owner.ToTable("__Setup_ProjectionRebuildOwnerCursor");
        owner.HasKey(x => new { x.OperationId, x.Owner });
        owner.Property(x => x.Owner).HasMaxLength(120);
        owner.Property(x => x.ManifestHash).HasMaxLength(64).IsRequired();
        owner.Property(x => x.ManifestJson).HasMaxLength(262144).IsRequired();
        owner.Property(x => x.SafeMissingCapability).HasMaxLength(1024).IsRequired();
        var evidence = model.Entity<ProjectionRebuildOwnerEvidence>();
        evidence.ToTable("__Setup_ProjectionRebuildOwnerEvidence");
        evidence.HasKey(x => new { x.OperationId, x.Owner, x.Stage });
        evidence.Property(x => x.Owner).HasMaxLength(120);
        evidence.Property(x => x.CanonicalProof).HasMaxLength(16384).IsRequired();
        evidence.Property(x => x.ProofDigest).HasMaxLength(64).IsRequired();
        var gate = model.Entity<ProjectionRebuildTenantGate>();
        gate.ToTable("__Setup_ProjectionRebuildTenantGate");
        gate.HasKey(x => x.TenantId);
        gate.Property(x => x.TenantId).ValueGeneratedNever();
        gate.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
        return model;
    }

    /// <summary>Parent must also register the model. No owner hooks are fabricated by this helper.</summary>
    public static IServiceCollection AddProjectionRebuildOperations(this IServiceCollection services)
    {
        services.TryAddScoped<ProjectionRebuildOperations>();
        services.TryAddSingleton<ProjectionRebuildExecutor>();
        services.AddHostedService<ProjectionRebuildWorker>();
        return services;
    }
}

public sealed record ProjectionRebuildOwnerStatus(string Owner, string Stage, long Cursor, bool StageComplete,
    string? SafeMissingCapability, string ManifestHash, IReadOnlyList<string> EvidenceDigests);
public sealed record ProjectionRebuildBridgeOwnerStatus(string Owner, bool SourceOnly, string Phase,
    Guid? AuthoritativeExportId, Guid? DerivedExportId, Guid? SelectedDatasetId, long? RequiredHead,
    long SchedulingCursor, bool Prepared, bool FinalVerified, string? ReferencedProofDigest);
public sealed record ProjectionRebuildBridgeStatus(int ProtocolVersion, string Phase, Guid OldGeneration,
    bool Published, long? InitialHead, long? PreparedHead, long? FinalHead, string PlanDigest,
    string? InitialDrainDigest, string? FinalDrainDigest, string? FinalBarrierDigest,
    IReadOnlyList<ProjectionRebuildBridgeOwnerStatus> OwnerWork);
public sealed record ProjectionRebuildStatus(Guid Id, Guid Generation, string State, string Stage, long Version,
    string Mode, long InitialHead, long CutoverHead, long FinalHead, bool CancellationRequested, string? SafeErrorCode,
    IReadOnlyList<ProjectionRebuildOwnerStatus> Owners, ProjectionRebuildBridgeStatus? Bridge = null);
public sealed record ProjectionRebuildList(IReadOnlyList<ProjectionRebuildStatus> Items, string? Continuation);
public sealed class ProjectionRebuildRequest { public string Target { get; set; } = "TenantGlobalCatalog"; }
public sealed class ProjectionRebuildQuery { public string? Continuation { get; set; } public int PageSize { get; set; } = 25; }

public sealed class ProjectionRebuildOperations(OberstoneDbContext db, IRequestScope scope, IDataProtectionProvider protection)
{
    public const string Permission = "setup.messaging.rebuild";
    public const string SystemAdminPermission = "setup.messaging.system-admin";
    private readonly IDataProtector protector = protection.CreateProtector("OberstoneERP.Setup.Rebuild.List.v1");
    private sealed record ListCursor(Guid TenantId, Guid CompanyId, int Offset);

    public void Authorize()
    {
        Api.RequirePermission(scope, Permission);
        Api.RequirePermission(scope, SystemAdminPermission);
        if (scope.TenantId == Guid.Empty || scope.CompanyId == Guid.Empty || scope.UserId == Guid.Empty)
            throw new ApiException(403, "invalid_scope", "An authenticated tenant, company and user scope is required.");
    }

    public async Task<ProjectionRebuildStatus> EnqueueAsync(ProjectionRebuildRequest request, HttpContext http, CancellationToken ct)
    {
        Authorize();
        if (request.Target != nameof(RebuildMode.TenantGlobalCatalog))
            throw new ApiException(400, "SeparateGlobalEpochRequired", "Only tenant-wide global-catalog rebuilds are supported; company-only rebuild requires a separate global epoch.");
        RequireRequestTransaction();
        var gate = await db.Set<ProjectionRebuildTenantGate>().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId, ct);
        if (gate is null)
        {
            gate = new() { TenantId = scope.TenantId };
            db.Add(gate);
            await db.SaveChangesAsync(ct); // Unique tenant key arbitrates concurrent first requests; outer tx owns rollback.
        }
        if (gate.ActiveOperationId is not null)
            throw new ApiException(409, "RebuildAlreadyActive", "The tenant already has a rebuild requiring completion or safe cancellation.");
        var head = await Head(db, ct);
        var now = DateTime.UtcNow.Ticks;
        var operation = new ProjectionRebuildOperation
        {
            Id = Guid.CreateVersion7(), Generation = Guid.NewGuid(), TenantId = scope.TenantId,
            RequestedCompanyId = scope.CompanyId, RequestedUserId = scope.UserId,
            InitialHead = head, CreatedUtcTicks = now, UpdatedUtcTicks = now
        };
        db.Add(operation);
        gate.ActiveOperationId = operation.Id;
        gate.Version++;
        foreach (var owner in SetupComposition.Owners)
            db.Add(new ProjectionRebuildOwnerCursor { OperationId = operation.Id, Owner = owner });
        Audit(db, operation, "Enqueued", "", scope.UserId, http);
        await db.SaveChangesAsync(ct);
        Api.SetEtag(http, operation.Version);
        http.Response.Headers.Location = $"/api/v1/setup/messaging/rebuilds/{operation.Id}";
        return await StatusAsync(operation.Id, ct);
    }

    public async Task<ProjectionRebuildStatus> StatusAsync(Guid id, CancellationToken ct)
    {
        Authorize();
        var operation = await db.Set<ProjectionRebuildOperation>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.TenantId == scope.TenantId, ct) ?? throw NotFound();
        return await Describe(db, operation, ct);
    }

    public async Task<ProjectionRebuildList> ListAsync(ProjectionRebuildQuery query, CancellationToken ct)
    {
        Authorize();
        var offset = 0;
        if (query.Continuation is not null)
        {
            try
            {
                if (query.Continuation.Length > 4096) throw new CryptographicException();
                var value = JsonSerializer.Deserialize<ListCursor>(protector.Unprotect(query.Continuation));
                if (value is null || value.TenantId != scope.TenantId || value.CompanyId != scope.CompanyId || value.Offset < 0)
                    throw new CryptographicException();
                offset = value.Offset;
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException)
            { throw new ApiException(400, "InvalidContinuation", "Continuation is invalid for this scope."); }
        }
        var size = Api.PageSize(query.PageSize);
        var rows = await db.Set<ProjectionRebuildOperation>().AsNoTracking().Where(x => x.TenantId == scope.TenantId)
            .OrderBy(x => x.CreatedUtcTicks).ThenBy(x => x.Id).Skip(offset).Take(size + 1).ToListAsync(ct);
        var items = new List<ProjectionRebuildStatus>();
        foreach (var row in rows.Take(size)) items.Add(await Describe(db, row, ct));
        if ((long)offset + size > int.MaxValue) throw new ApiException(400, "InvalidContinuation", "Continuation is out of range.");
        return new(items, rows.Count > size ? protector.Protect(JsonSerializer.Serialize(new ListCursor(scope.TenantId, scope.CompanyId, offset + size))) : null);
    }

    public async Task<ProjectionRebuildStatus> ControlAsync(Guid id, bool cancel, HttpContext http, CancellationToken ct)
    {
        Authorize();
        RequireRequestTransaction();
        var operation = await db.Set<ProjectionRebuildOperation>().SingleOrDefaultAsync(x => x.Id == id && x.TenantId == scope.TenantId, ct) ?? throw NotFound();
        Api.RequireVersion(http, operation.Version);
        if (operation.State is "Succeeded" or "Cancelled")
            throw new ApiException(409, "RebuildTerminal", "A terminal operation cannot be changed.");
        var v2 = db.Model.FindEntityType(typeof(ProjectionRebuildBridgeState)) is not null &&
            await db.Set<ProjectionRebuildBridgeState>().AsNoTracking()
                .AnyAsync(x => x.OperationId == id && x.ProtocolVersion == 2, ct);
        if (cancel)
        {
            // v2 cancellation is a durable request only: the claimed bridge authenticates an
            // atomic old-context abort, or finishes recovery if publication already occurred.
            if (!v2 && operation.Stage >= RebuildStage.Fence)
                throw new ApiException(409, "RebuildRequiresRecovery", "A fenced rebuild must recover through catch-up and gate release; cancellation is unsafe.");
            operation.CancellationRequested = true;
        }
        else
        {
            if (v2)
            {
                if (operation.LeaseOwner is not null && operation.LeaseUntilUtcTicks > DateTime.UtcNow.Ticks)
                    throw new ApiException(409, "RebuildWorkerActive", "An active claimed worker already owns recovery.");
                // Preserve cancellation intent: before publication recovery performs safe abort;
                // after publication it finishes the published generation and final release.
            }
            else if (operation.CancellationRequested || operation.State is not ("WaitingOwners" or "Failed"))
                throw new ApiException(409, "RebuildNotRetryable", "Only a non-cancelling waiting or failed operation can be retried.");
            operation.State = "Pending";
            operation.SafeErrorCode = null;
        }
        operation.Version++;
        operation.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
        Audit(db, operation, cancel ? "CancellationRequested" : "RetryRequested", "", scope.UserId, http);
        await db.SaveChangesAsync(ct);
        Api.SetEtag(http, operation.Version);
        return await Describe(db, operation, ct);
    }

    private void RequireRequestTransaction()
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Projection rebuild writes require the ROOT request middleware transaction.");
    }
    private static ApiException NotFound() => new(404, "RebuildNotFound", "The rebuild was not found in the current tenant scope.");
    internal static async Task<long> Head(OberstoneDbContext db, CancellationToken ct) =>
        await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1)
            .Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;
    internal static void Audit(OberstoneDbContext db, ProjectionRebuildOperation operation, string action, string safeCode,
        Guid actor = default, HttpContext? http = null)
    {
        db.Add(new ProjectionRebuildAudit
        {
            Id = Guid.CreateVersion7(), OperationId = operation.Id, OperationVersion = operation.Version,
            RecordedUtcTicks = DateTime.UtcNow.Ticks, ActorUserId = actor, Action = action,
            Stage = operation.Stage.ToString(), SafeCode = safeCode,
            TraceId = http is null ? "" : http.TraceIdentifier[..Math.Min(http.TraceIdentifier.Length, 256)],
            IdempotencyKeyDigest = http is null ? "" : RebuildProofs.Digest(Encoding.UTF8.GetBytes(http.Request.Headers["Idempotency-Key"].ToString()))
        });
    }
    internal static async Task<ProjectionRebuildStatus> Describe(OberstoneDbContext db, ProjectionRebuildOperation operation, CancellationToken ct)
    {
        var owners = await db.Set<ProjectionRebuildOwnerCursor>().AsNoTracking().Where(x => x.OperationId == operation.Id).OrderBy(x => x.Owner).ToListAsync(ct);
        var evidence = await db.Set<ProjectionRebuildOwnerEvidence>().AsNoTracking().Where(x => x.OperationId == operation.Id).ToListAsync(ct);
        var bridge = db.Model.FindEntityType(typeof(ProjectionRebuildBridgeState)) is null ? null :
            await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == operation.Id, ct);
        List<ProjectionRebuildBridgeOwnerWork> work = bridge is null ? [] : await db.Set<ProjectionRebuildBridgeOwnerWork>().AsNoTracking()
            .Where(x => x.OperationId == operation.Id).OrderBy(x => x.Owner).ToListAsync(ct);
        var bridgeStatus = bridge is null ? null : new ProjectionRebuildBridgeStatus(bridge.ProtocolVersion,
            bridge.Phase.ToString(), bridge.OldGeneration, bridge.Published, bridge.FrozenH0, bridge.PreparedHead,
            bridge.FinalHead, bridge.PlanDigest, bridge.InitialDrainDigest, bridge.FinalDrainDigest, bridge.FinalVerificationDigest,
            work.Select(x => new ProjectionRebuildBridgeOwnerStatus(x.Owner, x.SourceOnly, x.Phase.ToString(),
                x.AuthoritativeExportId, x.DerivedExportId, x.DatasetId, x.RequiredHead, x.SchedulingCursor,
                x.Prepared, x.FinalVerified, x.ReferencedProofDigest)).ToArray());
        return new(operation.Id, operation.Generation, operation.State, bridge?.Phase.ToString() ?? operation.Stage.ToString(), operation.Version,
            operation.Mode.ToString(), operation.InitialHead, operation.CutoverHead, operation.FinalHead, operation.CancellationRequested, operation.SafeErrorCode,
            owners.Select(x => new ProjectionRebuildOwnerStatus(x.Owner, x.Stage.ToString(), x.Cursor, x.StageComplete,
                x.SafeMissingCapability.Length == 0 ? null : x.SafeMissingCapability, x.ManifestHash,
                evidence.Where(e => e.Owner == x.Owner).OrderBy(e => e.Stage).Select(e => e.ProofDigest).ToArray())).ToArray(), bridgeStatus);
    }
}

/// <summary>
/// Bounded worker; claims and evidence use ROOT infrastructure transactions, while owner hooks execute in
/// separately created scopes with no ambient/root transaction. CAS + renewable lease prevents live overlap;
/// claim fencing is also mandatory inside owner hooks for expired-worker/crash safety.
/// </summary>
public sealed class ProjectionRebuildExecutor(IServiceScopeFactory scopes)
{
    private const int BatchSize = 100;
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    public async Task<int> ResumePendingAsync(int maximumOperations, CancellationToken ct)
    {
        maximumOperations = Math.Clamp(maximumOperations, 1, 16);
        List<Guid> ids;
        await using (var scan = scopes.CreateAsyncScope())
        {
            var db = scan.ServiceProvider.GetRequiredService<OberstoneDbContext>();
            var now = DateTime.UtcNow.Ticks;
            ids = await db.Set<ProjectionRebuildOperation>().AsNoTracking()
                .Where(x => (x.State == "Pending" || x.State == "Running" || x.State == "WaitingOwners") && x.LeaseUntilUtcTicks < now)
                .OrderBy(x => x.UpdatedUtcTicks).ThenBy(x => x.Id).Take(maximumOperations).Select(x => x.Id).ToListAsync(ct);
        }
        var processed = 0;
        foreach (var id in ids) if (await ExecuteOneAsync(id, ct)) processed++;
        return processed;
    }

    public async Task<bool> ExecuteOneAsync(Guid id, CancellationToken ct)
    {
        var worker = Guid.NewGuid();
        ProjectionRebuildOperation operation;
        await using (var claimScope = scopes.CreateAsyncScope())
        {
            var db = claimScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
            var now = DateTime.UtcNow.Ticks;
            var row = await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null || row.State is "Succeeded" or "Cancelled" or "Failed" || row.LeaseUntilUtcTicks >= now) return false;
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var changed = await db.Set<ProjectionRebuildOperation>().Where(x => x.Id == id && x.Version == row.Version && x.LeaseUntilUtcTicks < now)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseOwner, (Guid?)worker)
                    .SetProperty(x => x.LeaseUntilUtcTicks, now + Lease.Ticks).SetProperty(x => x.ClaimNumber, row.ClaimNumber + 1)
                    .SetProperty(x => x.Version, row.Version + 1).SetProperty(x => x.State, "Running"), ct);
            if (changed != 1) return false;
            operation = await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleAsync(x => x.Id == id, ct);
            ProjectionRebuildOperations.Audit(db, operation, "Claimed", "");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var heartbeat = RenewLeaseAsync(id, worker, linked);
        var v2Protocol = false;
        try
        {
            // Dispatch before legacy cancellation or advertised owner-hook preflight. An enrolled
            // v2 operation must never fall back to per-owner publication or ordinary cancellation.
            await using (var bridgeScope = scopes.CreateAsyncScope())
            {
                var bridgeDb = bridgeScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
                var enrolled = bridgeDb.Model.FindEntityType(typeof(ProjectionRebuildBridgeState)) is not null &&
                    await bridgeDb.Set<ProjectionRebuildBridgeState>().AsNoTracking()
                        .AnyAsync(x => x.OperationId == id && x.ProtocolVersion == 2, linked.Token);
                var bridge = bridgeScope.ServiceProvider.GetService<IProjectionRebuildBridge>();
                v2Protocol = enrolled || (operation.Mode == RebuildMode.TenantGlobalCatalog && bridge is not null);
                if (v2Protocol)
                {
                    if (bridge is null) throw new InvalidOperationException("RebuildV2BridgeUnavailable");
                    var step = await bridge.TakeBoundedStepAsync(id, worker, operation.ClaimNumber, linked.Token);
                    if (step.State is not ("Succeeded" or "Cancelled"))
                        await PersistAsync(id, worker, (_, current) =>
                        {
                            // Waiting for a real source queue or recovery remains resumable and
                            // retains the tenant mutex and all owner tokens. Finalizer owns terminals.
                            if (current.State is not ("Succeeded" or "Cancelled"))
                            {
                                current.State = "Pending";
                                current.SafeErrorCode = step.SafeCode;
                            }
                            return Task.CompletedTask;
                        }, "BridgeStepRecorded", linked.Token);
                    return true;
                }
            }
            if (operation.CancellationRequested)
            {
                await PersistAsync(id, worker, async (db, current) =>
                {
                    current.State = "Cancelled";
                    await FreeTenantGate(db, current, linked.Token);
                }, "Cancelled", linked.Token);
                return true;
            }
            // Preflight ALL owners before any owner mutates a shadow generation.
            var manifests = new Dictionary<string, (RebuildManifest Manifest, string Hash)>();
            var missing = new Dictionary<string, string>();
            await using (var ownerScope = scopes.CreateAsyncScope())
            {
                var hooks = ownerScope.ServiceProvider.GetServices<IModuleRebuild>().ToArray();
                foreach (var owner in SetupComposition.Owners)
                {
                    var candidates = hooks.Where(x => x.Manifest.Owner == owner).ToArray();
                    if (candidates.Length != 1) { missing[owner] = candidates.Length == 0 ? "OwnerHookNotRegistered" : "ConflictingOwnerHooks"; continue; }
                    var capabilities = candidates[0].Capabilities.Missing(candidates[0].Manifest.Kind);
                    if (capabilities.Count > 0) { missing[owner] = string.Join(",", capabilities); continue; }
                    try { manifests[owner] = (candidates[0].Manifest, candidates[0].Manifest.Hash()); }
                    catch (InvalidOperationException) { missing[owner] = "InvalidProjectionManifest"; }
                }
            }
            // Owner epoch CAS is PREPARE, not visibility publication. This legacy operator has no
            // bridge to the actual epoch runtime's single tenant visibility pointer, all-source writer
            // fence/drain Hcut barrier, independently reconstructed expectations, or fixed final head.
            // Never let even fully advertised hooks manufacture a mixed-visible cutover or success.
            if (missing.Count == 0)
                foreach (var owner in SetupComposition.Owners)
                    missing[owner] = RebuildInfrastructureBridge.MissingReason;
            if (missing.Count > 0)
            {
                await PersistAsync(id, worker, async (db, current) =>
                {
                    current.State = "WaitingOwners"; current.SafeErrorCode = "MissingOwnerCapability";
                    foreach (var owner in await db.Set<ProjectionRebuildOwnerCursor>().Where(x => x.OperationId == id).ToListAsync(linked.Token))
                        owner.SafeMissingCapability = missing.GetValueOrDefault(owner.Owner, "");
                }, "WaitingOwners", linked.Token);
                return true;
            }
            foreach (var ownerName in SetupComposition.Owners)
            {
                linked.Token.ThrowIfCancellationRequested();
                RebuildContext context;
                await using (var readScope = scopes.CreateAsyncScope())
                {
                    var db = readScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
                    var current = await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleAsync(x => x.Id == id, linked.Token);
                    if (current.CancellationRequested) break;
                    var cursor = await db.Set<ProjectionRebuildOwnerCursor>().AsNoTracking().SingleAsync(x => x.OperationId == id && x.Owner == ownerName, linked.Token);
                    if (cursor.StageComplete) continue;
                    var manifest = manifests[ownerName];
                    if (cursor.ManifestHash.Length > 0 && cursor.ManifestHash != manifest.Hash) throw new InvalidOperationException("Manifest changed.");
                    var rows = await db.Set<ProjectionRebuildOwnerEvidence>().AsNoTracking().Where(x => x.OperationId == id && x.Owner == ownerName).OrderBy(x => x.Stage).ToListAsync(linked.Token);
                    var proofs = rows.Select(x =>
                    {
                        if (RebuildProofs.Digest(Encoding.UTF8.GetBytes(x.CanonicalProof)) != x.ProofDigest) throw new InvalidOperationException("Evidence digest mismatch.");
                        return JsonSerializer.Deserialize<RebuildProof>(x.CanonicalProof) ?? throw new InvalidOperationException("Evidence invalid.");
                    }).ToArray();
                    context = new(new(id, current.Generation, current.TenantId, current.Mode, ownerName, manifest.Hash,
                        cursor.OldEpoch, current.Generation, current.InitialHead, current.CutoverHead, current.ClaimNumber, current.FinalHead), current.Stage, cursor.Cursor, BatchSize, proofs, manifest.Manifest);
                }
                RebuildStepResult result;
                await using (var independentOwnerScope = scopes.CreateAsyncScope())
                {
                    var hook = independentOwnerScope.ServiceProvider.GetServices<IModuleRebuild>().Single(x => x.Manifest.Owner == ownerName);
                    if (hook.Manifest.Hash() != context.Binding.ManifestHash || hook.Capabilities.Missing(hook.Manifest.Kind).Count != 0)
                        throw new InvalidOperationException("Owner capability changed.");
                    result = await hook.ExecuteAsync(context, linked.Token); // NO ROOT transaction alive here.
                }
                if (result.MissingCapability is not null)
                {
                    await PersistAsync(id, worker, async (db, current) =>
                    {
                        current.State = "WaitingOwners"; current.SafeErrorCode = "MissingOwnerCapability";
                        var cursor = await db.Set<ProjectionRebuildOwnerCursor>().SingleAsync(x => x.OperationId == id && x.Owner == ownerName, linked.Token);
                        cursor.SafeMissingCapability = "OwnerReportedMissingStageCapability:" + context.Stage;
                    }, "WaitingOwners", linked.Token);
                    return true; // Never expose arbitrary owner error strings.
                }
                RebuildProofs.Validate(context, result);
                await PersistAsync(id, worker, async (db, current) =>
                {
                    if (current.Stage != context.Stage) throw new InvalidOperationException("Stage changed.");
                    var cursor = await db.Set<ProjectionRebuildOwnerCursor>().SingleAsync(x => x.OperationId == id && x.Owner == ownerName, linked.Token);
                    if (cursor.Cursor != context.Cursor || cursor.StageComplete) throw new InvalidOperationException("Cursor changed.");
                    cursor.ManifestHash = context.Binding.ManifestHash;
                    cursor.ManifestJson = JsonSerializer.Serialize(manifests[ownerName].Manifest);
                    cursor.SafeMissingCapability = "";
                    cursor.Cursor = result.NextCursor; cursor.StageComplete = result.StageComplete;
                    if (result.Proof is not null)
                    {
                        cursor.OldEpoch = result.Proof.Binding.OldEpoch;
                        var canonical = RebuildProofs.Canonical(result.Proof);
                        if (canonical.Length > 16384) throw new InvalidOperationException("Evidence too large.");
                        db.Add(new ProjectionRebuildOwnerEvidence { OperationId = id, Owner = ownerName, Stage = context.Stage,
                            CanonicalProof = canonical, ProofDigest = RebuildProofs.Digest(Encoding.UTF8.GetBytes(canonical)), RecordedUtcTicks = DateTime.UtcNow.Ticks });
                    }
                }, result.StageComplete ? "OwnerStageProven" : "OwnerBatchAdvanced", linked.Token);
            }
            await PersistAsync(id, worker, async (db, current) =>
            {
                var cursors = await db.Set<ProjectionRebuildOwnerCursor>().Where(x => x.OperationId == id).ToListAsync(linked.Token);
                if (current.CancellationRequested && current.Stage < RebuildStage.Fence)
                {
                    current.State = "Cancelled";
                    await FreeTenantGate(db, current, linked.Token);
                }
                else if (cursors.Count == SetupComposition.Owners.Length && cursors.All(x => x.Stage == current.Stage && x.StageComplete))
                {
                    if (current.Stage == RebuildStage.Release)
                    {
                        // Completion follows ten independently validated proofs per owner, not a status setter.
                        var count = await db.Set<ProjectionRebuildOwnerEvidence>().CountAsync(x => x.OperationId == id, linked.Token);
                        if (count != SetupComposition.Owners.Length * Enum.GetValues<RebuildStage>().Length) throw new InvalidOperationException("Incomplete terminal evidence.");
                        current.State = "Succeeded";
                        await FreeTenantGate(db, current, linked.Token);
                    }
                    else
                    {
                        if (current.Stage == RebuildStage.Drain)
                        {
                            current.CutoverHead = await ProjectionRebuildOperations.Head(db, linked.Token);
                            var drain = await db.Set<ProjectionRebuildOwnerEvidence>().Where(x => x.OperationId == id && x.Stage == RebuildStage.Drain).ToListAsync(linked.Token);
                            if (drain.Any(x => JsonSerializer.Deserialize<RebuildProof>(x.CanonicalProof) is not DrainRebuildProof p || p.PublishedLogHead > current.CutoverHead))
                                throw new InvalidOperationException("Drain head is not durable.");
                        }
                        if (current.Stage == RebuildStage.Cutover)
                            current.FinalHead = await ProjectionRebuildOperations.Head(db, linked.Token);
                        current.Stage++;
                        foreach (var cursor in cursors) { cursor.Stage = current.Stage; cursor.Cursor = 0; cursor.StageComplete = false; }
                        current.State = "Pending";
                    }
                }
                else current.State = "Pending";
            }, "ProgressRecorded", linked.Token);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested || linked.IsCancellationRequested) { return true; }
        catch (Exception)
        {
            // Never persist exception messages: they may contain payloads, connection strings or credentials.
            await PersistAsync(id, worker, (_, current) =>
            {
                if (v2Protocol)
                {
                    if (current.State is not ("Succeeded" or "Cancelled"))
                    {
                        current.State = "Pending";
                        current.SafeErrorCode = "RebuildRecoveryRequired";
                    }
                }
                else
                {
                    current.State = "Failed";
                    current.SafeErrorCode = "OwnerProofOrExecutionRejected";
                }
                return Task.CompletedTask;
            }, "Failed", ct);
            return true;
        }
        finally
        {
            linked.Cancel();
            try { await heartbeat; } catch (OperationCanceledException) { }
            await ReleaseLeaseAsync(id, worker, CancellationToken.None);
        }
    }

    private async Task PersistAsync(Guid id, Guid worker, Func<OberstoneDbContext, ProjectionRebuildOperation, Task> action,
        string auditAction, CancellationToken ct)
    {
        await using var rootScope = scopes.CreateAsyncScope();
        var db = rootScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var current = await db.Set<ProjectionRebuildOperation>().SingleAsync(x => x.Id == id, ct);
        if (current.LeaseOwner != worker || current.LeaseUntilUtcTicks <= DateTime.UtcNow.Ticks)
            throw new OperationCanceledException("Worker lease lost.", ct);
        await action(db, current);
        current.Version++; current.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
        ProjectionRebuildOperations.Audit(db, current, auditAction, current.SafeErrorCode ?? "");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task RenewLeaseAsync(Guid id, Guid worker, CancellationTokenSource cancellation)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
            while (await timer.WaitForNextTickAsync(cancellation.Token))
            {
                await using var rootScope = scopes.CreateAsyncScope();
                var db = rootScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
                var now = DateTime.UtcNow.Ticks;
                var changed = await db.Set<ProjectionRebuildOperation>().Where(x => x.Id == id && x.LeaseOwner == worker && x.LeaseUntilUtcTicks > now)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseUntilUtcTicks, now + Lease.Ticks), cancellation.Token);
                if (changed != 1) { cancellation.Cancel(); return; }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch { cancellation.Cancel(); } // Fail closed on inability to maintain durable ownership.
    }

    private async Task ReleaseLeaseAsync(Guid id, Guid worker, CancellationToken ct)
    {
        await using var rootScope = scopes.CreateAsyncScope();
        var db = rootScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await db.Set<ProjectionRebuildOperation>().Where(x => x.Id == id && x.LeaseOwner == worker)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseOwner, (Guid?)null).SetProperty(x => x.LeaseUntilUtcTicks, 0L), ct);
    }
    private static async Task FreeTenantGate(OberstoneDbContext db, ProjectionRebuildOperation operation, CancellationToken ct)
    {
        var gate = await db.Set<ProjectionRebuildTenantGate>().SingleAsync(x => x.TenantId == operation.TenantId, ct);
        if (gate.ActiveOperationId != operation.Id) throw new InvalidOperationException("Tenant gate changed.");
        gate.ActiveOperationId = null; gate.Version++;
    }
}

public sealed class ProjectionRebuildWorker(ProjectionRebuildExecutor executor, ILogger<ProjectionRebuildWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try { await executor.ResumePendingAsync(4, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch { logger.LogWarning("Projection rebuild polling failed; durable pending operations will be retried."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

/// <summary>Optional owner replay utility for the actual package's GZip payloads; no arbitrary type loading.</summary>
public static class ProjectionRebuildPayload
{
    public const int MaximumBytes = 1024 * 1024;
    public static JsonElement Decode(RebuildManifest manifest, string eventName, string serializationTypeName,
        byte[] compressedPayload, Guid tenantId)
    {
        _ = manifest.Hash(); // Closed owner prefix and projection-only role validation.
        if (tenantId == Guid.Empty || compressedPayload.Length > MaximumBytes ||
            !manifest.Handlers.Any(x => x.EventType == eventName && x.SerializationTypeName == serializationTypeName))
            throw new InvalidOperationException("Rebuild payload is outside the registered projection manifest or bounds.");
        using var input = new MemoryStream(compressedPayload, writable: false);
        using var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = gzip.Read(buffer, 0, buffer.Length)) != 0)
        {
            if (output.Length + read > MaximumBytes) throw new InvalidOperationException("Rebuild payload exceeds decompression bounds.");
            output.Write(buffer, 0, read);
        }
        using var document = JsonDocument.Parse(output.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Invalid rebuild payload scope.");
        var properties = document.RootElement.EnumerateObject().ToArray();
        var tenants = properties.Where(x => x.Name.Equals("TenantId", StringComparison.OrdinalIgnoreCase)).ToArray();
        var companies = properties.Where(x => x.Name.Equals("CompanyId", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (tenants.Length != 1 || tenants[0].Value.ValueKind != JsonValueKind.String ||
            !tenants[0].Value.TryGetGuid(out var tenant) || tenant != tenantId || companies.Length != 1 ||
            companies[0].Value.ValueKind != JsonValueKind.String || !companies[0].Value.TryGetGuid(out _))
            throw new InvalidOperationException("Invalid rebuild payload scope.");
        return document.RootElement.Clone();
    }
}

public sealed class ProjectionRebuildCreateEndpoint(ProjectionRebuildOperations operations) : Endpoint<ProjectionRebuildRequest, ProjectionRebuildStatus>
{
    public override void Configure()
    {
        Post("/api/v1/setup/messaging/rebuilds");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([ProjectionRebuildOperations.Permission, ProjectionRebuildOperations.SystemAdminPermission])));
    }
    public override async Task HandleAsync(ProjectionRebuildRequest request, CancellationToken ct) =>
        await Send.OkAsync(await operations.EnqueueAsync(request, HttpContext, ct), ct);
}
public sealed class ProjectionRebuildListEndpoint(ProjectionRebuildOperations operations) : Endpoint<ProjectionRebuildQuery, ProjectionRebuildList>
{
    public override void Configure()
    {
        Get("/api/v1/setup/messaging/rebuilds");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([ProjectionRebuildOperations.Permission, ProjectionRebuildOperations.SystemAdminPermission])));
    }
    public override async Task HandleAsync(ProjectionRebuildQuery request, CancellationToken ct) => await Send.OkAsync(await operations.ListAsync(request, ct), ct);
}
public sealed class ProjectionRebuildDetailEndpoint(ProjectionRebuildOperations operations) : EndpointWithoutRequest<ProjectionRebuildStatus>
{
    public override void Configure()
    {
        Get("/api/v1/setup/messaging/rebuilds/{id:guid}");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([ProjectionRebuildOperations.Permission, ProjectionRebuildOperations.SystemAdminPermission])));
    }
    public override async Task HandleAsync(CancellationToken ct)
    {
        var status = await operations.StatusAsync(Route<Guid>("id"), ct);
        Api.SetEtag(HttpContext, status.Version);
        await Send.OkAsync(status, ct);
    }
}
public sealed class ProjectionRebuildRetryEndpoint(ProjectionRebuildOperations operations) : EndpointWithoutRequest<ProjectionRebuildStatus>
{
    public override void Configure()
    {
        Post("/api/v1/setup/messaging/rebuilds/{id:guid}/retry");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([ProjectionRebuildOperations.Permission, ProjectionRebuildOperations.SystemAdminPermission])));
    }
    public override async Task HandleAsync(CancellationToken ct) => await Send.OkAsync(await operations.ControlAsync(Route<Guid>("id"), false, HttpContext, ct), ct);
}
public sealed class ProjectionRebuildCancelEndpoint(ProjectionRebuildOperations operations) : EndpointWithoutRequest<ProjectionRebuildStatus>
{
    public override void Configure()
    {
        Post("/api/v1/setup/messaging/rebuilds/{id:guid}/cancel");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([ProjectionRebuildOperations.Permission, ProjectionRebuildOperations.SystemAdminPermission])));
    }
    public override async Task HandleAsync(CancellationToken ct) => await Send.OkAsync(await operations.ControlAsync(Route<Guid>("id"), true, HttpContext, ct), ct);
}
