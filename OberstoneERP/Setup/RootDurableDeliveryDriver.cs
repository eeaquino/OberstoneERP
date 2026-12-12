using System.Collections.Concurrent;
using Anoi.ModuleMessenger.Core;
using Anoi.ModuleMessenger.Core.Engines;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Anoi.ModuleMessenger.Transport.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OberstoneERP.Infrastructure.Setup;

public sealed class RootDurableDeliveryOptions { public int PollIntervalMilliseconds { get; set; } = 250; }
public enum RootConsumerDeliveryState { Waiting, Fenced, Current, Retrying }
/// <summary>Ordinary delivery observations only. NEVER a canonical, replay, cutover or release proof.</summary>
public sealed record RootConsumerDeliveryHealth(string Consumer, RootConsumerDeliveryState State, long AppliedThrough,
    long DurableHead, string? SafeErrorCode, DateTimeOffset ObservedAt);

/// <summary>Sole local named-consumer delivery driver. Boot, wakes, explicit passes and polling share ONE lock
/// per consumer; actual native CatchUpProcessor/dispatcher/serializer/storage perform all ordinary effects.
/// Durable pending work is the original append-only log minus original native consumer offsets, NOT memory.</summary>
public sealed class RootDurableDeliveryDriver : BackgroundService
{
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<RootDurableDeliveryDriver> logger;
    private readonly int interval;
    private readonly IReadOnlyDictionary<string, Type>[] maps;
    private readonly string[] consumers;
    private readonly SemaphoreSlim[] consumerLocks;
    private readonly long[] observedOffsets;
    private readonly SemaphoreSlim wake = new(0, 1);
    private readonly ConcurrentDictionary<string, RootConsumerDeliveryHealth> observations = new(StringComparer.Ordinal);
    public RootDurableDeliveryDriver(IServiceScopeFactory scopes, MessagingRegistration registration,
        IOptions<RootDurableDeliveryOptions> options, IOptions<CatchUpOptions> nativeOptions, ILogger<RootDurableDeliveryDriver> logger)
    {
        this.scopes = scopes; this.logger = logger; interval = options.Value.PollIntervalMilliseconds;
        if (interval is < 25 or > 60000) throw new InvalidOperationException("DurableDeliveryPollingIntervalInvalid");
        if (!nativeOptions.Value.StopOnError) throw new InvalidOperationException("DurableDeliveryNativeStopOnErrorRequired");
        consumers = registration.ConsumerNames.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (consumers.Length == 0 || consumers.Any(x => !SetupComposition.Owners.Contains(x, StringComparer.Ordinal)))
            throw new InvalidOperationException("DurableDeliveryClosedNamedConsumersRequired");
        maps = consumers.Select(x => (IReadOnlyDictionary<string, Type>)new Dictionary<string, Type>(registration.GetEventTypesForConsumer(x), StringComparer.Ordinal)).ToArray();
        consumerLocks = consumers.Select(_ => new SemaphoreSlim(1, 1)).ToArray(); observedOffsets = new long[consumers.Length];
    }
    public void Wake() { try { wake.Release(); } catch (SemaphoreFullException) { } } // Lost/coalesced hints cannot lose durable work.
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await PumpOnceAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Ordinary durable delivery pass failed: {SafeErrorCode}", "DeliveryPassFailed"); }
            try { await wake.WaitAsync(TimeSpan.FromMilliseconds(interval), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
    /// <summary>Runs ordinary native catch-up only when that global consumer has NO held tenant gate.
    /// Gate precheck is a hint; runtime GuardWrite still serializes/rejects a fence race inside owner writes.</summary>
    public async Task<IReadOnlyList<RootConsumerDeliveryHealth>> PumpOnceAsync(CancellationToken ct = default)
    {
        await Task.WhenAll(consumers.Select((_, index) => PumpConsumer(index, ct)));
        return await ReadHealthAsync(ct);
    }
    private async Task PumpConsumer(int index, CancellationToken ct)
    {
        var name = consumers[index]; await consumerLocks[index].WaitAsync(ct);
        try
        {
            await using var scope = scopes.CreateAsyncScope(); var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<OberstoneDbContext>();
            var native = sp.GetRequiredService<IConsumerOffsetStorage>(); long before, head; bool fenced;
            // Consistent bounded preflight only; dispose BEFORE invoking any native owner handler.
            await using (var read = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct))
            {
                fenced = await db.Set<ProjectionModuleEpoch>().AsNoTracking().AnyAsync(x => x.Owner == name && x.Fenced, ct);
                before = await native.GetLastProcessedOffsetAsync(name, ct);
                head = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1).Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;
                var maximum = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
                if (head != maximum || before > head || before < observedOffsets[index]) throw new InvalidOperationException("EventLogIntegrityChanged");
                observedOffsets[index] = before;
                await read.CommitAsync(ct);
            }
            if (fenced) { observations[name] = new(name, RootConsumerDeliveryState.Fenced, before, head, null, DateTimeOffset.UtcNow); return; }
            if (before < head) await sp.GetRequiredService<CatchUpProcessor>().CatchUpAsync(name, maps[index], ct);
            var after = await native.GetLastProcessedOffsetAsync(name, ct);
            if (after < observedOffsets[index]) throw new InvalidOperationException("EventLogIntegrityChanged");
            observedOffsets[index] = after;
            observations[name] = new(name, after >= head ? RootConsumerDeliveryState.Current : RootConsumerDeliveryState.Waiting, after, head, null, DateTimeOffset.UtcNow);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            var code = error is InvalidOperationException { Message: "EventLogIntegrityChanged" } ? "LogIntegrityChanged" : "OrdinaryConsumerDeliveryFailed";
            // Do not leak exceptions, payloads, database strings or claim identifiers, and NEVER infer progress.
            observations[name] = new(name, RootConsumerDeliveryState.Retrying, 0, 0, code, DateTimeOffset.UtcNow);
            logger.LogWarning("Ordinary consumer delivery is retained for retry: {Consumer}, {SafeErrorCode}", name, code);
        }
        finally { consumerLocks[index].Release(); }
    }
    /// <summary>Reads ACTUAL native offsets/head/fences. In-memory state supplies only the last safe error observation.</summary>
    public async Task<IReadOnlyList<RootConsumerDeliveryHealth>> ReadHealthAsync(CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OberstoneDbContext>(); var offsets = sp.GetRequiredService<IConsumerOffsetStorage>();
        await using var read = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var head = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1).Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;
        var maximum = await db.Set<EventLog>().AsNoTracking().MaxAsync(x => (long?)x.SequenceNumber, ct) ?? 0;
        var fenced = await db.Set<ProjectionModuleEpoch>().AsNoTracking().Where(x => x.Fenced).Select(x => x.Owner).Distinct().ToArrayAsync(ct);
        var result = new List<RootConsumerDeliveryHealth>();
        foreach (var name in consumers)
        {
            var offset = await offsets.GetLastProcessedOffsetAsync(name, ct); observations.TryGetValue(name, out var last);
            var integrity = head != maximum || offset > head || last?.SafeErrorCode == "LogIntegrityChanged";
            var state = integrity ? RootConsumerDeliveryState.Retrying : fenced.Contains(name, StringComparer.Ordinal) ? RootConsumerDeliveryState.Fenced : offset >= head ? RootConsumerDeliveryState.Current : last?.State == RootConsumerDeliveryState.Retrying ? RootConsumerDeliveryState.Retrying : RootConsumerDeliveryState.Waiting;
            result.Add(new(name, state, offset, head, integrity ? "LogIntegrityChanged" : state == RootConsumerDeliveryState.Retrying ? last?.SafeErrorCode : null, last?.ObservedAt ?? DateTimeOffset.UtcNow));
        }
        await read.CommitAsync(ct);
        return result;
    }
}

public static class RootDurableDeliveryRegistration
{
    /// <summary>Call AFTER the actual native messaging registration. Replaces ONLY transport and startup consumer
    /// initializer; actual native OutboxRelayWorker stays registered and solely owns publication lease completion.</summary>
    public static IServiceCollection AddRootDurableHandoffDelivery(this IServiceCollection services, Action<RootDurableDeliveryOptions>? configure = null)
    {
        services.AddOptions<RootDurableDeliveryOptions>(); if (configure is not null) services.Configure(configure);
        services.Configure<CatchUpOptions>(x => x.StopOnError = true);
        foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService) && (x.ImplementationType == typeof(ErpMessagingInitializer) || x.ImplementationInstance is ErpMessagingInitializer || x.ImplementationFactory?.Method.ReturnType == typeof(ErpMessagingInitializer))).ToArray()) services.Remove(descriptor);
        services.TryAddSingleton<RootDurableDeliveryDriver>(); services.TryAddSingleton<RootDurableHandoffTransport>();
        services.RemoveAll<IMessageTransport>(); services.AddSingleton<IMessageTransport>(sp => sp.GetRequiredService<RootDurableHandoffTransport>());
        services.AddHostedService<RootDurableDeliveryDriver>(sp => sp.GetRequiredService<RootDurableDeliveryDriver>());
        return services;
    }
}
