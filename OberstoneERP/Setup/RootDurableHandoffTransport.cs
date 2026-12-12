using System.Data;
using System.Transactions;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Transport.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Local durable-mailbox transport, NOT an assertion that downstream consumers applied the event.
/// The unchanged native relay appends first and alone completes its real outbox lease after this acknowledgment.
/// No consumer handler, offset, receipt, outbox status or rebuild admission is changed here.</summary>
public sealed class RootDurableHandoffTransport(IServiceScopeFactory scopes, RootDurableDeliveryDriver delivery) : IMessageTransport
{
    public const int MaximumPayloadBytes = 1024 * 1024;
    public async Task RouteEventAsync(EventEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.SequenceNumber <= 0 || envelope.EventId == Guid.Empty || envelope.Timestamp == default ||
            string.IsNullOrWhiteSpace(envelope.EventName) || string.IsNullOrWhiteSpace(envelope.TypeName) ||
            envelope.Payload is null || envelope.Payload.Length is < 1 or > MaximumPayloadBytes)
            throw new InvalidOperationException("DurableHandoffIdentityRequired");
        // Never authenticate the caller's uncommitted/ambient transaction. A fresh actual ROOT connection reads
        // committed data in an independent provider-portable Serializable read transaction.
        using var suppress = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var metadata = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber == envelope.SequenceNumber)
            .Select(x => new { x.EventId, x.EventName, x.EventVersion, x.TypeName, x.Timestamp, Bytes = x.Payload.Length }).SingleOrDefaultAsync(cancellationToken);
        if (metadata is null || metadata.EventId != envelope.EventId || metadata.EventName != envelope.EventName ||
            metadata.EventVersion != envelope.EventVersion || metadata.TypeName != envelope.TypeName || metadata.Bytes != envelope.Payload.Length ||
            ProjectionCanonicalEvidence.StorageAuditPrecision(metadata.Timestamp) != ProjectionCanonicalEvidence.StorageAuditPrecision(envelope.Timestamp))
            throw new InvalidOperationException("DurableHandoffCommittedEnvelopeMismatch");
        var payload = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber == envelope.SequenceNumber).Select(x => x.Payload).SingleAsync(cancellationToken);
        if (!payload.AsSpan().SequenceEqual(envelope.Payload)) throw new InvalidOperationException("DurableHandoffCommittedPayloadMismatch");
        var head = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1).Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(cancellationToken) ?? 0;
        var maximum = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, cancellationToken) ?? 0;
        if (head != maximum || head < envelope.SequenceNumber) throw new InvalidOperationException("DurableHandoffCommittedHeadMismatch");
        // Header audit equality is exact at the real EF timestamp representation (100us); raw payload bytes,
        // including all original payload audit digits, are compared EXACTLY, never rounded or decoded.
        await tx.CommitAsync(cancellationToken); suppress.Complete();
        delivery.Wake(); // Coalesced hint only. Durable log + original offsets, not this wake, retain pending work.
    }
}
