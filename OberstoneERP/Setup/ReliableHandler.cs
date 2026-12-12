using System.Security.Cryptography;
using System.Text;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Atomic application deduplication. Only explicit projection roles have generation receipts.</summary>
public sealed class ReliableHandler<TEvent, THandler>(THandler inner, OberstoneDbContext db,
    ProjectionEpochRuntime? projections = null, IProjectionHandlerRegistry? registry = null)
    : IIntegrationEventHandler<TEvent>
    where TEvent : IIntegrationEvent
    where THandler : class, IIntegrationEventHandler<TEvent>
{
    private static readonly string Consumer = typeof(THandler).Assembly.GetName().Name!;
    private static readonly string Effect = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(typeof(THandler).FullName!)));
    public async Task HandleAsync(TEvent message, CancellationToken cancellationToken = default)
    {
        if (message.EventId == Guid.Empty) throw new InvalidOperationException("An event must have a durable identity.");
        if (message.GetType().GetProperty("TenantId")?.GetValue(message) is not Guid tenant || tenant == Guid.Empty)
            throw new InvalidOperationException("A setup event must establish its tenant scope.");
        var company = message.GetType().GetProperty("CompanyId")?.GetValue(message) is Guid id ? id : Guid.Empty;
        var payloadHash = Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message, message.GetType())));
        var registration = registry?.Find(typeof(THandler), typeof(TEvent));
        var projection = registration?.Role == RebuildHandlerRole.Projection;
        if (registration is not null && registration.Owner != Consumer) throw new InvalidOperationException("Projection registry ownership mismatch.");
        if (projection && projections is null) throw new InvalidOperationException("Projection runtime is not registered.");
        var existingScope = projections?.Current;
        if (existingScope?.IsStandby == true && !projection) throw new InvalidOperationException("Only explicitly registered projections may execute in standby.");
        IDisposable? scope = null;
        try
        {
            if (existingScope is not null)
            {
                if (existingScope.Owner != Consumer || existingScope.TenantId != tenant || existingScope.CompanyId != company ||
                    existingScope.ReadOnly)
                    throw new InvalidOperationException("The event does not match its trusted execution scope.");
                if (existingScope.Import is { } provenance && (!projection || !existingScope.IsStandby ||
                    provenance.FactEventId != message.EventId || provenance.ContractName != message.GetType().FullName ||
                    provenance.CanonicalPayloadHash != payloadHash))
                    throw new InvalidOperationException("The event differs from its sealed import contract/identity/payload.");
            }
            else if (projections is not null)
                scope = await projections.EnterCurrentEventAsync(Consumer, tenant, company, cancellationToken);
            var generation = projection ? projections!.Current!.GenerationId : ProjectionGenerations.Legacy;
            if (await Exists(message.EventId, tenant, company, generation, payloadHash, projection, cancellationToken)) return;
            try
            {
                var ownsTransaction = db.Database.CurrentTransaction is null;
                await using var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null;
                if (projections is not null) await projections.GuardWriteAsync(Consumer, tenant, cancellationToken);
                // Recheck under the gate lock: a duplicate must not execute a second side effect.
                if (await Exists(message.EventId, tenant, company, generation, payloadHash, projection, cancellationToken)) return;
                await inner.HandleAsync(message, cancellationToken);
                if (projection)
                {
                    db.Add(new ProjectionGenerationReceipt
                    {
                        Id = ProjectionEpochRuntime.ReceiptId(Consumer, Effect, message.EventId), TenantId = tenant,
                        CompanyId = company, GenerationId = generation, Consumer = Consumer, Effect = Effect,
                        EventId = message.EventId, PayloadHash = payloadHash, ProcessedAt = DateTimeOffset.UtcNow
                    });
                }
                else db.Add(new SetupEventReceipt
                {
                    Consumer = Consumer, Effect = Effect, EventId = message.EventId,
                    TenantId = tenant, PayloadHash = payloadHash, ProcessedAt = DateTimeOffset.UtcNow
                });
                await db.SaveChangesAsync(cancellationToken);
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                if (!await Exists(message.EventId, tenant, company, generation, payloadHash, projection, cancellationToken)) throw;
            }
            catch { db.ChangeTracker.Clear(); throw; }
        }
        finally { scope?.Dispose(); }
    }
    private async Task<bool> Exists(Guid eventId, Guid tenantId, Guid companyId, Guid generation,
        string hash, bool projection, CancellationToken ct)
    {
        var stable = await db.Set<SetupEventReceipt>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Consumer == Consumer && x.Effect == Effect && x.EventId == eventId, ct);
        if (stable is not null && (stable.TenantId != tenantId || stable.PayloadHash != hash))
            throw new InvalidOperationException("The event identity was reused with a different scope or payload.");
        if (!projection) return stable is not null;
        // Identity checks span ALL generations; generation replay does not authorize changing payloads.
        if (await db.Set<ProjectionGenerationReceipt>().AsNoTracking().AnyAsync(x => x.Consumer == Consumer && x.Effect == Effect && x.EventId == eventId &&
            (x.TenantId != tenantId || x.CompanyId != companyId || x.PayloadHash != hash), ct))
            throw new InvalidOperationException("The event identity was reused with a different scope or payload.");
        return await db.Set<ProjectionGenerationReceipt>().AsNoTracking().AnyAsync(x => x.Consumer == Consumer && x.Effect == Effect && x.EventId == eventId &&
            x.TenantId == tenantId && x.CompanyId == companyId && x.GenerationId == generation, ct);
    }
}

public sealed class SetupEventReceipt
{
    public string Consumer { get; set; } = "";
    public string Effect { get; set; } = "";
    public Guid EventId { get; set; }
    public Guid TenantId { get; set; }
    public string PayloadHash { get; set; } = "";
    public DateTimeOffset ProcessedAt { get; set; }
}
public sealed class SetupRequestReceipt
{
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public string RouteHash { get; set; } = "";
    public string KeyHash { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public int StatusCode { get; set; }
    public string ContentType { get; set; } = "application/json";
    public string ResponseBody { get; set; } = "";
    public string? Etag { get; set; }
    public string? Location { get; set; }
    public string RequiredPermissionsJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; }
}
