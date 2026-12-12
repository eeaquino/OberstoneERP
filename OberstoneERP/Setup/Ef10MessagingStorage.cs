using System.Data;
using System.Data.Common;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Engines;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Replaces the 1.0.1 storage binaries' pre-EF10 ExecuteUpdate calls, not their schema or contracts.</summary>
public static class Ef10MessagingStorageRegistration
{
    /// <summary>Call AFTER AddReliableErpMessaging / UseEntityFrameworkCore with the same central DbContext.</summary>
    public static IServiceCollection AddEf10MessagingStorage<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext
    {
        services.RemoveAll<IOutboxStorage>();
        services.RemoveAll<IOutboxAdminStorage>();
        services.RemoveAll<IEventStoreStorage>();
        services.RemoveAll<IConsumerOffsetStorage>();
        services.RemoveAll<Ef10MessagingStorage>();
        services.AddScoped<Ef10MessagingStorage>(sp => new(sp.GetRequiredService<TDbContext>(),
            sp.GetRequiredService<IOptions<OutboxRelayOptions>>()));
        services.AddScoped<IOutboxStorage>(sp => sp.GetRequiredService<Ef10MessagingStorage>());
        services.AddScoped<IOutboxAdminStorage>(sp => sp.GetRequiredService<Ef10MessagingStorage>());
        services.AddScoped<IEventStoreStorage>(sp => sp.GetRequiredService<Ef10MessagingStorage>());
        services.AddScoped<IConsumerOffsetStorage>(sp => sp.GetRequiredService<Ef10MessagingStorage>());
        return services;
    }
}

/// <summary>
/// Relational, durable storage using the actual package entities and the application's existing context.
/// Mutations acquire the singleton head's database write lock before reading mutable state. This lock is
/// held through commit (also across processes); it intentionally serializes the messaging writers.
/// No process-local lock, EF InMemory fallback, schema replacement, or legacy storage call is used.
/// Production providers must be integration-tested for their transaction/deadlock behavior.
/// </summary>
public sealed class Ef10MessagingStorage(DbContext db, IOptions<OutboxRelayOptions> options)
    : IOutboxStorage, IOutboxAdminStorage, IEventStoreStorage, IConsumerOffsetStorage
{
    private readonly OutboxRelayOptions relay = options.Value;
    private IQueryable<OutboxMessage> Outbox => db.Set<OutboxMessage>().AsNoTracking();
    private RetryBackoff Backoff => new(TimeSpan.FromSeconds(relay.RetryBackoffSeconds),
        TimeSpan.FromSeconds(relay.MaxRetryBackoffSeconds));

    public async Task SaveMessageAsync(EventEnvelope envelope, ITransactionContext context, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(context);
        var native = context.GetTransaction();
        var transaction = native switch
        {
            IDbContextTransaction ef => ef.GetDbTransaction(),
            DbTransaction ado => ado,
            _ => throw new InvalidOperationException("Messaging requires a relational EF/ADO transaction.")
        };
        if (!ReferenceEquals(transaction.Connection, db.Database.GetDbConnection()))
            throw new InvalidOperationException("Outbox and business writes must use the same connection.");
        var current = db.Database.CurrentTransaction;
        if (current is not null && !ReferenceEquals(current.GetDbTransaction(), transaction))
            throw new InvalidOperationException("Outbox transaction differs from the context's current transaction.");
        // A raw external transaction may be enlisted, but is never committed/disposed here.
        var enlistment = current is null ? await db.Database.UseTransactionAsync(transaction, ct) : null;
        var row = new OutboxMessage
        {
            Id = envelope.EventId, EventName = envelope.EventName, EventVersion = envelope.EventVersion,
            TypeName = envelope.TypeName, Payload = envelope.Payload, CreatedAt = envelope.Timestamp.ToUniversalTime()
        };
        try
        {
            db.Set<OutboxMessage>().Add(row);
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached;
            if (enlistment is not null) await enlistment.DisposeAsync();
        }
    }

    public Task<IReadOnlyList<EventEnvelope>> GetUnpublishedMessagesAsync(int batchSize, string leaseOwner,
        TimeSpan leaseDuration, CancellationToken ct = default) => Mutate(async () =>
    {
        ValidateLease(leaseOwner, leaseDuration);
        if (batchSize <= 0) return (IReadOnlyList<EventEnvelope>)Array.Empty<EventEnvelope>();
        var now = DateTimeOffset.UtcNow;
        // SQLite cannot translate DateTimeOffset ordering/comparisons. Keep provider-neutral SQL boolean
        // predicates, then compare UTC instants under the transaction's write lock, never before claiming.
        var rows = await Outbox.Where(x => !x.IsPublished && !x.IsDeadLetter && x.LeaseOwner == null).ToListAsync(ct);
        var selected = rows.Where(x => x.LeaseExpiresAt is null || x.LeaseExpiresAt <= now)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(batchSize).ToArray();
        var result = new List<EventEnvelope>();
        foreach (var row in selected)
        {
            var expires = now.Add(leaseDuration);
            var changed = await Outbox.Where(x => x.Id == row.Id && !x.IsPublished && !x.IsDeadLetter &&
                x.LeaseOwner == null && x.LeaseExpiresAt == row.LeaseExpiresAt).ExecuteUpdateAsync(s =>
            {
                s.SetProperty(x => x.LeaseOwner, leaseOwner);
                s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)expires);
            }, ct);
            if (changed == 1) result.Add(Envelope(row));
        }
        return (IReadOnlyList<EventEnvelope>)result;
    }, ct);

    public Task MarkAsPublishedAsync(Guid eventId, CancellationToken ct = default) => Complete(eventId, null, ct);
    public Task MarkAsPublishedAsync(Guid eventId, string leaseOwner, CancellationToken ct = default) => Complete(eventId, leaseOwner, ct);
    private async Task Complete(Guid id, string? owner, CancellationToken ct)
    {
        await Mutate(async () =>
        {
            var row = await Outbox.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null || row.IsPublished || row.IsDeadLetter || !Owns(row, owner, DateTimeOffset.UtcNow)) return false;
            return await Outbox.Where(x => x.Id == id && !x.IsPublished && !x.IsDeadLetter &&
                x.LeaseOwner == row.LeaseOwner && x.LeaseExpiresAt == row.LeaseExpiresAt).ExecuteUpdateAsync(s =>
            {
                s.SetProperty(x => x.IsPublished, true);
                s.SetProperty(x => x.LeaseOwner, (string?)null);
                s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)null);
            }, ct) == 1;
        }, ct);
    }

    public Task RecordFailureAsync(Guid id, string error, CancellationToken ct = default) => Failure(id, error, null, relay.MaxRetryCount, Backoff, ct);
    public Task RecordFailureAsync(Guid id, string error, int maxRetryCount, CancellationToken ct = default) => Failure(id, error, null, maxRetryCount, Backoff, ct);
    public Task RecordFailureAsync(Guid id, string error, string leaseOwner, int maxRetryCount, CancellationToken ct = default) => Failure(id, error, leaseOwner, maxRetryCount, Backoff, ct);
    public Task RecordFailureAsync(Guid id, string error, string leaseOwner, int maxRetryCount, RetryBackoff retryBackoff,
        CancellationToken ct = default) => Failure(id, error, leaseOwner, maxRetryCount, retryBackoff, ct);
    private async Task Failure(Guid id, string error, string? owner, int maximum, RetryBackoff backoff, CancellationToken ct)
    {
        if (maximum <= 0) throw new ArgumentOutOfRangeException(nameof(maximum));
        // Package schema caps LastError at 2000; full exception strings must not break recovery writes.
        error = error.Length > 2000 ? error[..2000] : error;
        await Mutate(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var row = await Outbox.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null || row.IsPublished || row.IsDeadLetter || !Owns(row, owner, now)) return false;
            var count = checked(row.RetryCount + 1);
            var dead = count >= maximum;
            DateTimeOffset? due = dead ? null : now.Add(backoff.ForAttempt(count));
            return await Outbox.Where(x => x.Id == id && !x.IsPublished && !x.IsDeadLetter &&
                x.RetryCount == row.RetryCount && x.LeaseOwner == row.LeaseOwner && x.LeaseExpiresAt == row.LeaseExpiresAt)
                .ExecuteUpdateAsync(s =>
                {
                    s.SetProperty(x => x.RetryCount, count);
                    s.SetProperty(x => x.LastError, error);
                    s.SetProperty(x => x.IsDeadLetter, dead);
                    s.SetProperty(x => x.LeaseOwner, (string?)null);
                    s.SetProperty(x => x.LeaseExpiresAt, due);
                }, ct) == 1;
        }, ct);
    }

    public Task<IReadOnlyList<EventEnvelope>> RecoverStaleLeasesAsync(string leaseOwner, TimeSpan leaseDuration,
        int maxRetryCount, CancellationToken ct = default) => Mutate(async () =>
    {
        ValidateLease(leaseOwner, leaseDuration);
        if (maxRetryCount <= 0) throw new ArgumentOutOfRangeException(nameof(maxRetryCount));
        var now = DateTimeOffset.UtcNow;
        var rows = await Outbox.Where(x => !x.IsPublished && !x.IsDeadLetter && x.LeaseOwner != null).ToListAsync(ct);
        var result = new List<EventEnvelope>();
        foreach (var row in rows.Where(x => x.LeaseExpiresAt is not null && x.LeaseExpiresAt <= now)
                     .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id))
        {
            var count = checked(row.RetryCount + 1);
            var dead = count >= maxRetryCount;
            DateTimeOffset? expires = dead ? null : now.Add(leaseDuration);
            var changed = await Outbox.Where(x => x.Id == row.Id && !x.IsPublished && !x.IsDeadLetter &&
                x.LeaseOwner == row.LeaseOwner && x.LeaseExpiresAt == row.LeaseExpiresAt && x.RetryCount == row.RetryCount)
                .ExecuteUpdateAsync(s =>
                {
                    s.SetProperty(x => x.RetryCount, count);
                    s.SetProperty(x => x.IsDeadLetter, dead);
                    s.SetProperty(x => x.LastError, "Recovered expired relay lease.");
                    s.SetProperty(x => x.LeaseOwner, dead ? null : leaseOwner);
                    s.SetProperty(x => x.LeaseExpiresAt, expires);
                }, ct);
            if (changed == 1 && !dead) result.Add(Envelope(row));
        }
        return (IReadOnlyList<EventEnvelope>)result;
    }, ct);

    public Task<bool> TryRenewLeaseAsync(Guid id, string leaseOwner, TimeSpan leaseDuration, CancellationToken ct = default) => Mutate(async () =>
    {
        ValidateLease(leaseOwner, leaseDuration);
        var now = DateTimeOffset.UtcNow;
        var row = await Outbox.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null || row.IsPublished || row.IsDeadLetter || !Owns(row, leaseOwner, now)) return false;
        var expires = now.Add(leaseDuration);
        return await Outbox.Where(x => x.Id == id && !x.IsPublished && !x.IsDeadLetter &&
            x.LeaseOwner == leaseOwner && x.LeaseExpiresAt == row.LeaseExpiresAt).ExecuteUpdateAsync(s =>
        {
            s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)expires);
        }, ct) == 1;
    }, ct);

    public async Task<IReadOnlyList<DeadLetterMessage>> GetDeadLettersAsync(int batchSize, CancellationToken ct = default)
    {
        if (batchSize <= 0) return [];
        var rows = await Outbox.Where(x => x.IsDeadLetter && !x.IsPublished).ToListAsync(ct);
        return rows.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(batchSize)
            .Select(x => new DeadLetterMessage(Envelope(x), x.RetryCount, x.LastError)).ToArray();
    }
    public Task<bool> RequeueAsync(Guid eventId, CancellationToken ct = default) => Mutate(async () =>
        await Outbox.Where(x => x.Id == eventId && !x.IsPublished && x.IsDeadLetter && x.LeaseOwner == null)
            .ExecuteUpdateAsync(s =>
            {
                s.SetProperty(x => x.IsDeadLetter, false);
                s.SetProperty(x => x.RetryCount, 0);
                s.SetProperty(x => x.LastError, (string?)null);
                s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)null);
            }, ct) == 1, ct);

    public Task<long> AppendEventAsync(EventEnvelope envelope, CancellationToken ct = default) => Mutate(async () =>
    {
        var logs = db.Set<EventLog>().AsNoTracking();
        var existing = await logs.SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
        if (existing is not null)
        {
            if (existing.EventName != envelope.EventName || existing.EventVersion != envelope.EventVersion ||
                existing.TypeName != envelope.TypeName || existing.Timestamp != envelope.Timestamp ||
                !existing.Payload.AsSpan().SequenceEqual(envelope.Payload))
                throw new InvalidOperationException("An immutable EventId cannot be reused with different content.");
            return existing.SequenceNumber;
        }
        var head = await db.Set<EventLogPosition>().AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        var sequence = checked(head.LastSequenceNumber + 1);
        var changed = await db.Set<EventLogPosition>().Where(x => x.Id == 1 && x.LastSequenceNumber == head.LastSequenceNumber)
            .ExecuteUpdateAsync(s => { s.SetProperty(x => x.LastSequenceNumber, sequence); }, ct);
        if (changed != 1) throw new DBConcurrencyException("Event-log sequence head CAS lost; transaction must be retried.");
        var row = new EventLog
        {
            SequenceNumber = sequence, EventId = envelope.EventId, EventName = envelope.EventName,
            EventVersion = envelope.EventVersion, TypeName = envelope.TypeName, Payload = envelope.Payload,
            Timestamp = envelope.Timestamp.ToUniversalTime()
        };
        await Insert(row, ct);
        return sequence;
    }, ct);

    public async Task<IReadOnlyList<EventEnvelope>> GetEventsSinceAsync(long sequenceNumber, int batchSize, CancellationToken ct = default)
    {
        if (batchSize <= 0) return [];
        if (sequenceNumber < 0) throw new InvalidOperationException("EventLogIntegrityChanged");
        // Authenticate only this bounded GLOBAL native batch, before any dispatcher can apply effects.
        // A private read transaction ends before returning; never hold its locks across native owner handlers.
        await using var read = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var rows = await db.Set<EventLog>().AsNoTracking().Where(x => x.SequenceNumber > sequenceNumber)
            .OrderBy(x => x.SequenceNumber).Take(batchSize).ToListAsync(ct);
        var head = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1).Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;
        var maximum = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
        if (head != maximum || sequenceNumber > head || rows.Count == 0 && sequenceNumber < head ||
            rows.Where((row, index) => row.SequenceNumber != checked(sequenceNumber + index + 1)).Any())
            throw new InvalidOperationException("EventLogIntegrityChanged");
        if (read is not null) await read.CommitAsync(ct);
        return rows.Select(x => new EventEnvelope
        {
            EventId = x.EventId, EventName = x.EventName, EventVersion = x.EventVersion, TypeName = x.TypeName,
            Payload = x.Payload, Timestamp = x.Timestamp, SequenceNumber = x.SequenceNumber
        }).ToArray();
    }

    public async Task<long> GetLastProcessedOffsetAsync(string consumerName, CancellationToken ct = default) =>
        await db.Set<ConsumerOffset>().AsNoTracking().Where(x => x.ConsumerName == consumerName)
            .Select(x => (long?)x.LastProcessedSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;

    public async Task UpdateLastProcessedOffsetAsync(string consumerName, long sequenceNumber, CancellationToken ct = default)
    {
        if (sequenceNumber < 0) throw new ArgumentOutOfRangeException(nameof(sequenceNumber));
        await Mutate(async () =>
        {
            await EnsureConsumer(consumerName, ct);
            var now = DateTimeOffset.UtcNow;
            return await db.Set<ConsumerOffset>().Where(x => x.ConsumerName == consumerName && x.LastProcessedSequenceNumber < sequenceNumber)
                .ExecuteUpdateAsync(s =>
                {
                    s.SetProperty(x => x.LastProcessedSequenceNumber, sequenceNumber);
                    s.SetProperty(x => x.UpdatedAt, now);
                }, ct);
        }, ct);
    }
    public async Task<bool> HasProcessedEventAsync(string consumerName, Guid eventId, CancellationToken ct = default) =>
        (await GetProcessedEventIdsAsync(consumerName, ct)).Contains(eventId);
    public Task MarkEventAsProcessedAsync(string consumerName, Guid eventId, CancellationToken ct = default) =>
        MarkEventAsProcessedAsync(consumerName, eventId, CatchUpOptions.DefaultIdempotencyWindowSize, ct);
    public async Task MarkEventAsProcessedAsync(string consumerName, Guid eventId, int windowSize, CancellationToken ct = default)
    {
        if (windowSize < 0) throw new ArgumentOutOfRangeException(nameof(windowSize));
        await Mutate(async () =>
        {
            await EnsureConsumer(consumerName, ct);
            var row = await db.Set<ConsumerOffset>().AsNoTracking().SingleAsync(x => x.ConsumerName == consumerName, ct);
            var ids = JsonSerializer.Deserialize<List<Guid>>(row.ProcessedEventIds) ?? [];
            if (!ids.Contains(eventId)) ids.Add(eventId);
            if (ids.Count > windowSize) ids.RemoveRange(0, ids.Count - windowSize);
            var json = JsonSerializer.Serialize(ids);
            var now = DateTimeOffset.UtcNow;
            return await db.Set<ConsumerOffset>().Where(x => x.ConsumerName == consumerName && x.ProcessedEventIds == row.ProcessedEventIds)
                .ExecuteUpdateAsync(s =>
                {
                    s.SetProperty(x => x.ProcessedEventIds, json);
                    s.SetProperty(x => x.UpdatedAt, now);
                }, ct);
        }, ct);
    }
    public async Task<HashSet<Guid>> GetProcessedEventIdsAsync(string consumerName, CancellationToken ct = default)
    {
        var json = await db.Set<ConsumerOffset>().AsNoTracking().Where(x => x.ConsumerName == consumerName)
            .Select(x => x.ProcessedEventIds).SingleOrDefaultAsync(ct);
        return json is null ? [] : JsonSerializer.Deserialize<HashSet<Guid>>(json) ?? [];
    }
    private async Task EnsureConsumer(string name, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > 255) throw new ArgumentOutOfRangeException(nameof(name), "Package consumer keys are limited to 255 characters.");
        if (!await db.Set<ConsumerOffset>().AsNoTracking().AnyAsync(x => x.ConsumerName == name, ct))
            await Insert(new ConsumerOffset { ConsumerName = name, ProcessedEventIds = "[]", UpdatedAt = DateTimeOffset.UtcNow }, ct);
    }

    private async Task<T> Mutate<T>(Func<Task<T>> action, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) throw new NotSupportedException("EF10 messaging storage requires a relational database with transactions and row write locks.");
        if (db.Database.CurrentTransaction is not null)
        {
            // Join the caller's transaction: never commit it, create an independent transaction, or retry only part of it.
            await LockHead(ct);
            return await action();
        }
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            for (var attempt = 0; ; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                IDbContextTransaction? tx = null;
                try
                {
                    // SQLite can reject BEGIN IMMEDIATE itself under contention, before any query.
                    tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                    await LockHead(ct);
                    var result = await action();
                    await tx.CommitAsync(ct);
                    return result;
                }
                catch (Exception ex) when (attempt < 15 && Retryable(ex))
                {
                    if (tx is not null) await tx.RollbackAsync(CancellationToken.None);
                    // Stagger competing PostgreSQL Serializable snapshots instead of synchronizing retries.
                    await Task.Delay(TimeSpan.FromMilliseconds(20 * (attempt + 1) + Random.Shared.Next(10, 40)), ct);
                }
                finally
                {
                    if (tx is not null) await tx.DisposeAsync();
                }
            }
        });
    }

    private async Task LockHead(CancellationToken ct)
    {
        // UPDATE acquires an actual database write lock, including when the value is unchanged.
        // Unlike SELECT + process semaphore, the lock also protects competing hosts and commit order.
        var changed = await db.Set<EventLogPosition>().Where(x => x.Id == 1)
            .ExecuteUpdateAsync(s => { s.SetProperty(x => x.LastSequenceNumber, x => x.LastSequenceNumber); }, ct);
        // MySQL UseAffectedRows can report zero for an unchanged but locked row; distinguish it
        // from a missing singleton rather than attempting a duplicate insert indefinitely.
        if (changed == 0 && !await db.Set<EventLogPosition>().AsNoTracking().AnyAsync(x => x.Id == 1, ct))
        {
            var last = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
            await Insert(new EventLogPosition { Id = 1, LastSequenceNumber = last }, ct);
        }
    }
    private async Task Insert<T>(T row, CancellationToken ct) where T : class
    {
        try { db.Set<T>().Add(row); await db.SaveChangesAsync(ct); }
        finally { db.Entry(row).State = EntityState.Detached; }
    }
    private static bool Retryable(Exception error)
    {
        for (Exception? ex = error; ex is not null; ex = ex.InnerException)
        {
            if (ex is DBConcurrencyException || ex is DbUpdateConcurrencyException) return true;
            var type = ex.GetType();
            // Only documented contention / uniqueness codes; do not disguise schema, validation or connection failures.
            var state = type.GetProperty("SqlState")?.GetValue(ex) as string;
            if (state is "40001" or "40P01" or "23505") return true;
            var number = type.GetProperty("Number")?.GetValue(ex);
            if (number is int n && n is 1205 or 2601 or 2627 or 3960 or 1213 or 1206 or 1062) return true;
            var sqlite = type.GetProperty("SqliteErrorCode")?.GetValue(ex);
            if (sqlite is int code && code is 5 or 6) return true;
            var extended = type.GetProperty("SqliteExtendedErrorCode")?.GetValue(ex);
            if (extended is int ext && ext is 1555 or 2067) return true;
        }
        return false;
    }
    private static bool Owns(OutboxMessage row, string? owner, DateTimeOffset now) => owner is null
        ? row.LeaseOwner is null // Legacy ownerless APIs may not steal another worker's active/stale lease.
        : row.LeaseOwner == owner && row.LeaseExpiresAt is not null && row.LeaseExpiresAt > now;
    private static void ValidateLease(string owner, TimeSpan duration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (owner.Length > 255) throw new ArgumentOutOfRangeException(nameof(owner), "Package lease owners are limited to 255 characters.");
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
    }
    private static EventEnvelope Envelope(OutboxMessage row) => new()
    {
        EventId = row.Id, EventName = row.EventName, EventVersion = row.EventVersion, TypeName = row.TypeName,
        Payload = row.Payload, Timestamp = row.CreatedAt
    };
}
