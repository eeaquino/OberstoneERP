using System.Reflection;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Engines;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OberstoneERP.Infrastructure.Setup;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class Ef10StorageTests
{
    [Fact]
    public async Task ActualPublisherAndActualRelayPublishBatchThenReplayAndPersistOffsets()
    {
        await using var fixture = await Fixture.Create();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
            var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                db.Add(new BusinessRow { Id = Guid.NewGuid(), Value = "rollback" });
                await publisher.PublishAsync(new Message { Text = "rollback" }, new EfTransactionContext(tx));
                await tx.RollbackAsync();
            }
            db.ChangeTracker.Clear();
            Assert.Empty(await db.Set<BusinessRow>().ToListAsync());
            Assert.Empty(await db.Set<OutboxMessage>().ToListAsync());
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                for (var i = 0; i < 3; i++)
                {
                    db.Add(new BusinessRow { Id = Guid.NewGuid(), Value = "commit " + i });
                    await publisher.PublishAsync(new Message { Text = "event " + i }, new EfTransactionContext(tx));
                }
                await tx.CommitAsync();
            }
            Assert.Equal(3, await db.Set<BusinessRow>().CountAsync());
            Assert.Equal(3, await db.Set<OutboxMessage>().CountAsync());
            Assert.IsType<Ef10MessagingStorage>(scope.ServiceProvider.GetRequiredService<IOutboxStorage>());
            Assert.Same(scope.ServiceProvider.GetRequiredService<IOutboxStorage>(), scope.ServiceProvider.GetRequiredService<IOutboxAdminStorage>());
        }
        // Run the actual package worker's batch, without starting the host or adding fake handlers/transports.
        var worker = fixture.Services.GetServices<IHostedService>().OfType<OutboxRelayWorker>().Single();
        var batch = typeof(OutboxRelayWorker).GetMethod("ProcessBatchAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)batch.Invoke(worker, [CancellationToken.None])!;
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
            Assert.Equal(3, await db.Set<OutboxMessage>().CountAsync(x => x.IsPublished));
            var logs = scope.ServiceProvider.GetRequiredService<IEventStoreStorage>();
            var events = await logs.GetEventsSinceAsync(0, 100);
            Assert.Equal(new long[] { 1, 2, 3 }, events.Select(x => x.SequenceNumber));
            var serializer = scope.ServiceProvider.GetRequiredService<IEventSerializer>();
            Assert.All(events, envelope => Assert.StartsWith("event ", serializer.DeserializePayload<Message>(envelope.Payload).Text));
            Assert.Equal(events[0].SequenceNumber, await logs.AppendEventAsync(events[0]));
            Assert.Equal(3, await db.Set<EventLog>().CountAsync());
            var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
            foreach (var envelope in events)
            {
                await offsets.MarkEventAsProcessedAsync("Finance.ReadModel", envelope.EventId);
                await offsets.UpdateLastProcessedOffsetAsync("Finance.ReadModel", envelope.SequenceNumber);
            }
        }
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
            Assert.Equal(3, await offsets.GetLastProcessedOffsetAsync("Finance.ReadModel"));
            Assert.Equal(3, (await offsets.GetProcessedEventIdsAsync("Finance.ReadModel")).Count);
            Assert.Equal(0, await offsets.GetLastProcessedOffsetAsync("Other.Consumer"));
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<IEventStoreStorage>().GetEventsSinceAsync(3, 100));
        }
    }

    [Fact]
    public async Task FailureBackoffDeadLetterAndRequeuePreserveIdentityAndOwnership()
    {
        await using var fixture = await Fixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
        var storage = scope.ServiceProvider.GetRequiredService<IOutboxStorage>();
        var admin = scope.ServiceProvider.GetRequiredService<IOutboxAdminStorage>();
        var envelope = await Save(scope.ServiceProvider, "retry me");
        Assert.Single(await storage.GetUnpublishedMessagesAsync(10, "a", TimeSpan.FromMinutes(1)));
        await storage.RecordFailureAsync(envelope.EventId, "foreign worker", "b", 3);
        Assert.Equal(0, (await db.Set<OutboxMessage>().AsNoTracking().SingleAsync()).RetryCount);
        var before = DateTimeOffset.UtcNow;
        await storage.RecordFailureAsync(envelope.EventId, "temporary", "a", 3);
        var failed = await db.Set<OutboxMessage>().AsNoTracking().SingleAsync();
        Assert.Null(failed.LeaseOwner);
        Assert.Equal(1, failed.RetryCount);
        Assert.True(failed.LeaseExpiresAt >= before.AddSeconds(30));
        Assert.Empty(await storage.GetUnpublishedMessagesAsync(10, "a", TimeSpan.FromMinutes(1)));
        for (var attempt = 2; attempt <= 3; attempt++)
        {
            await db.Set<OutboxMessage>().ExecuteUpdateAsync(s => { s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)DateTimeOffset.UtcNow.AddMinutes(-1)); });
            Assert.Single(await storage.GetUnpublishedMessagesAsync(10, "a", TimeSpan.FromMinutes(1)));
            await storage.RecordFailureAsync(envelope.EventId, "failure " + attempt, "a", 3);
        }
        var dead = Assert.Single(await admin.GetDeadLettersAsync(10));
        Assert.Equal(3, dead.RetryCount);
        Assert.Equal(envelope.EventId, dead.Envelope.EventId);
        Assert.Empty(await storage.GetUnpublishedMessagesAsync(10, "a", TimeSpan.FromMinutes(1)));
        Assert.True(await admin.RequeueAsync(envelope.EventId));
        Assert.False(await admin.RequeueAsync(envelope.EventId));
        var requeued = Assert.Single(await storage.GetUnpublishedMessagesAsync(10, "a", TimeSpan.FromMinutes(1)));
        Assert.Equal(envelope.Payload, requeued.Payload);
        await storage.MarkAsPublishedAsync(envelope.EventId, "a");
        Assert.False(await admin.RequeueAsync(envelope.EventId));
    }

    [Fact]
    public async Task ClaimRenewAndStaleRecoveryDoNotStealOrPublishLostLeases()
    {
        await using var fixture = await Fixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
        var storage = scope.ServiceProvider.GetRequiredService<IOutboxStorage>();
        var envelope = await Save(scope.ServiceProvider, "lease me");
        Assert.Single(await storage.GetUnpublishedMessagesAsync(1, "first", TimeSpan.FromMinutes(1)));
        Assert.Empty(await storage.GetUnpublishedMessagesAsync(1, "second", TimeSpan.FromMinutes(1)));
        Assert.False(await storage.TryRenewLeaseAsync(envelope.EventId, "second", TimeSpan.FromMinutes(1)));
        Assert.True(await storage.TryRenewLeaseAsync(envelope.EventId, "first", TimeSpan.FromMinutes(1)));
        await storage.MarkAsPublishedAsync(envelope.EventId, "second");
        Assert.False((await db.Set<OutboxMessage>().AsNoTracking().SingleAsync()).IsPublished);
        await db.Set<OutboxMessage>().ExecuteUpdateAsync(s => { s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)DateTimeOffset.UtcNow.AddMinutes(-1)); });
        Assert.False(await storage.TryRenewLeaseAsync(envelope.EventId, "first", TimeSpan.FromMinutes(1)));
        Assert.Single(await storage.RecoverStaleLeasesAsync("second", TimeSpan.FromMinutes(1), 3));
        await storage.MarkAsPublishedAsync(envelope.EventId, "first");
        Assert.False((await db.Set<OutboxMessage>().AsNoTracking().SingleAsync()).IsPublished);
        for (var i = 0; i < 2; i++)
        {
            await db.Set<OutboxMessage>().ExecuteUpdateAsync(s => { s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)DateTimeOffset.UtcNow.AddMinutes(-1)); });
            var recovered = await storage.RecoverStaleLeasesAsync("second", TimeSpan.FromMinutes(1), 3);
            Assert.Equal(i == 0 ? 1 : 0, recovered.Count);
        }
        Assert.Single(await scope.ServiceProvider.GetRequiredService<IOutboxAdminStorage>().GetDeadLettersAsync(10));
    }

    [Fact]
    public async Task ImmutableEventLogHeadAndOffsetUpdatesJoinAndRollbackOuterTransaction()
    {
        await using var fixture = await Fixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
        var logs = scope.ServiceProvider.GetRequiredService<IEventStoreStorage>();
        var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
        var envelope = await Save(scope.ServiceProvider, "immutable");
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Assert.Equal(1, await logs.AppendEventAsync(envelope));
            await offsets.UpdateLastProcessedOffsetAsync("consumer", 10);
            await tx.RollbackAsync();
        }
        Assert.Empty(await logs.GetEventsSinceAsync(0, 100));
        Assert.Equal(0, await offsets.GetLastProcessedOffsetAsync("consumer"));
        Assert.Equal(1, await logs.AppendEventAsync(envelope));
        Assert.Equal(1, (await db.Set<EventLogPosition>().AsNoTracking().SingleAsync()).LastSequenceNumber);
        await Assert.ThrowsAsync<InvalidOperationException>(() => logs.AppendEventAsync(envelope with { EventName = "altered" }));
        await offsets.UpdateLastProcessedOffsetAsync("consumer", 10);
        await offsets.UpdateLastProcessedOffsetAsync("consumer", 3);
        Assert.Equal(10, await offsets.GetLastProcessedOffsetAsync("consumer"));
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        foreach (var id in ids) await offsets.MarkEventAsProcessedAsync("consumer", id, 2);
        Assert.False(await offsets.HasProcessedEventAsync("consumer", ids[0]));
        Assert.True(await offsets.HasProcessedEventAsync("consumer", ids[1]));
        Assert.True(await offsets.HasProcessedEventAsync("consumer", ids[2]));
        Assert.False(await offsets.HasProcessedEventAsync("another", ids[2]));
    }

    [Fact]
    public async Task IndependentConnectionsSerializeClaimsSequenceHeadsAndConsumerMutations()
    {
        await using var fixture = await Fixture.Create();
        var envelopes = new List<EventEnvelope>();
        await using (var scope = fixture.Services.CreateAsyncScope())
            for (var i = 0; i < 8; i++) envelopes.Add(await Save(scope.ServiceProvider, "concurrent " + i));
        var claims = await Task.WhenAll(Enumerable.Range(0, 4).Select(worker => Task.Run(async () =>
        {
            await using var scope = fixture.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IOutboxStorage>()
                .GetUnpublishedMessagesAsync(8, "worker-" + worker, TimeSpan.FromMinutes(1));
        }))).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(8, claims.Sum(x => x.Count));
        Assert.Equal(8, claims.SelectMany(x => x).Select(x => x.EventId).Distinct().Count());
        var sequences = await Task.WhenAll(envelopes.Select((envelope, i) => Task.Run(async () =>
        {
            await using var scope = fixture.Services.CreateAsyncScope();
            var sequence = await scope.ServiceProvider.GetRequiredService<IEventStoreStorage>().AppendEventAsync(envelope);
            var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
            await offsets.MarkEventAsProcessedAsync("concurrent", envelope.EventId);
            await offsets.UpdateLastProcessedOffsetAsync("concurrent", i + 1);
            return sequence;
        }))).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(Enumerable.Range(1, 8).Select(x => (long)x), sequences.Order());
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
            Assert.Equal(8, await offsets.GetLastProcessedOffsetAsync("concurrent"));
            Assert.Equal(8, (await offsets.GetProcessedEventIdsAsync("concurrent")).Count);
            Assert.Equal(8, (await scope.ServiceProvider.GetRequiredService<IEventStoreStorage>().GetEventsSinceAsync(0, 100)).Count);
        }
    }

    public sealed class StorageProviderFactAttribute : FactAttribute
    {
        public StorageProviderFactAttribute(string variable)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable)))
                Skip = $"Parent-owned empty storage database not supplied: {variable}.";
        }
    }

    [StorageProviderFact("OBERSTONE_STORAGE_TEST_SQLSERVER")]
    public Task SqlServerRealStorageLockClaimHeadOffsetAndRecovery() => VerifyRealProvider("SqlServer", "OBERSTONE_STORAGE_TEST_SQLSERVER");
    [StorageProviderFact("OBERSTONE_STORAGE_TEST_POSTGRESQL")]
    public Task PostgreSqlRealStorageLockClaimHeadOffsetAndRecovery() => VerifyRealProvider("PostgreSql", "OBERSTONE_STORAGE_TEST_POSTGRESQL");
    [StorageProviderFact("OBERSTONE_STORAGE_TEST_MYSQL")]
    public Task MySqlRealStorageLockClaimHeadOffsetAndRecovery() => VerifyRealProvider("MySql", "OBERSTONE_STORAGE_TEST_MYSQL");

    // Fail closed BEFORE configuring a provider or opening any connection. Parent provisions/cleans up.
    private static void GuardStorageDatabase(string provider, string connection)
    {
        const string prefix = "OberstoneSetupTests_";
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Explicit storage test connection required.");
        string name;
        switch (provider)
        {
            case "SqlServer":
                var sql = new SqlConnectionStringBuilder(connection);
                if (!string.IsNullOrEmpty(sql.AttachDBFilename)) throw new InvalidOperationException("Attached database files forbidden.");
                name = sql.InitialCatalog;
                break;
            case "PostgreSql": name = new NpgsqlConnectionStringBuilder(connection).Database ?? ""; break;
            case "MySql": name = new MySqlConnectionStringBuilder(connection).Database; break;
            default: throw new InvalidOperationException("Unknown storage provider.");
        }
        var suffix = name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : "";
        if (!(Guid.TryParseExact(suffix, "N", out var id) || Guid.TryParseExact(suffix, "D", out id)) || id == Guid.Empty)
            throw new InvalidOperationException("Storage test database must be exactly OberstoneSetupTests_ plus a nonempty GUID.");
    }

    private static async Task VerifyRealProvider(string providerName, string variable)
    {
        var connection = Environment.GetEnvironmentVariable(variable) ?? throw new InvalidOperationException("Storage connection disappeared.");
        GuardStorageDatabase(providerName, connection);
        var builder = new DbContextOptionsBuilder<StorageDb>();
        switch (providerName)
        {
            case "SqlServer": builder.UseSqlServer(connection); break;
            case "PostgreSql": builder.UseNpgsql(connection); break;
            case "MySql": builder.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36))); break;
        }
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<StorageDb>(_ => new(builder.Options));
        services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<StorageDb>());
        services.AddEf10MessagingStorage<StorageDb>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
            GuardStorageDatabase(providerName, db.Database.GetConnectionString()!);
            Assert.True(await db.Database.EnsureCreatedAsync(), "Supply an initially empty parent-owned storage database; schema reuse is forbidden.");
            var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                db.Add(new BusinessRow { Id = Guid.NewGuid(), Value = "rollback" });
                await publisher.PublishAsync(new Message { Text = "rollback" }, new EfTransactionContext(tx));
                await tx.RollbackAsync();
            }
            db.ChangeTracker.Clear();
            Assert.Empty(await db.Set<BusinessRow>().ToListAsync());
            Assert.Empty(await db.Set<OutboxMessage>().ToListAsync());
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                for (var i = 0; i < 3; i++)
                {
                    db.Add(new BusinessRow { Id = Guid.NewGuid(), Value = "commit " + i });
                    await publisher.PublishAsync(new Message { Text = "real relay " + i }, new EfTransactionContext(tx));
                }
                await tx.CommitAsync();
            }
            Assert.Equal(3, await db.Set<BusinessRow>().CountAsync());
        }
        var worker = provider.GetServices<IHostedService>().OfType<OutboxRelayWorker>().Single();
        await (Task)typeof(OutboxRelayWorker).GetMethod("ProcessBatchAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(worker, [CancellationToken.None])!;
        var envelopes = new List<EventEnvelope>();
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
            Assert.Equal(3, await db.Set<OutboxMessage>().CountAsync(x => x.IsPublished));
            var logs = scope.ServiceProvider.GetRequiredService<IEventStoreStorage>();
            var replay = await logs.GetEventsSinceAsync(0, 100);
            Assert.Equal(new long[] { 1, 2, 3 }, replay.Select(x => x.SequenceNumber));
            Assert.Equal(1, await logs.AppendEventAsync(replay[0]));
            await Assert.ThrowsAsync<InvalidOperationException>(() => logs.AppendEventAsync(replay[0] with { Payload = [1, 2, 3] }));
            for (var i = 0; i < 8; i++) envelopes.Add(await Save(scope.ServiceProvider, "parallel " + i));
        }
        // Real independent provider connections, not a shared DbContext or connection singleton.
        var claims = await Task.WhenAll(Enumerable.Range(0, 4).Select(workerId => Task.Run(async () =>
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IOutboxStorage>()
                .GetUnpublishedMessagesAsync(8, "provider-worker-" + workerId, TimeSpan.FromMinutes(2));
        }))).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(8, claims.Sum(x => x.Count));
        Assert.Equal(8, claims.SelectMany(x => x).Select(x => x.EventId).Distinct().Count());
        var sequences = await Task.WhenAll(envelopes.Select((envelope, i) => Task.Run(async () =>
        {
            await using var scope = provider.CreateAsyncScope();
            var number = await scope.ServiceProvider.GetRequiredService<IEventStoreStorage>().AppendEventAsync(envelope);
            var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
            await offsets.MarkEventAsProcessedAsync("provider.concurrent", envelope.EventId);
            await offsets.UpdateLastProcessedOffsetAsync("provider.concurrent", i + 1);
            return number;
        }))).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(Enumerable.Range(4, 8).Select(x => (long)x), sequences.Order());
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StorageDb>();
            var storage = scope.ServiceProvider.GetRequiredService<IOutboxStorage>();
            var admin = scope.ServiceProvider.GetRequiredService<IOutboxAdminStorage>();
            var offsets = scope.ServiceProvider.GetRequiredService<IConsumerOffsetStorage>();
            var logs = scope.ServiceProvider.GetRequiredService<IEventStoreStorage>();
            Assert.Equal(8, await offsets.GetLastProcessedOffsetAsync("provider.concurrent"));
            Assert.Equal(8, (await offsets.GetProcessedEventIdsAsync("provider.concurrent")).Count);
            await offsets.UpdateLastProcessedOffsetAsync("provider.concurrent", 2);
            Assert.Equal(8, await offsets.GetLastProcessedOffsetAsync("provider.concurrent"));
            Assert.Equal(0, await offsets.GetLastProcessedOffsetAsync("provider.independent"));
            Assert.Equal(11, (await logs.GetEventsSinceAsync(0, 100)).Count);
            Assert.Equal(11, (await db.Set<EventLogPosition>().AsNoTracking().SingleAsync()).LastSequenceNumber);
            for (var owner = 0; owner < claims.Length; owner++)
                foreach (var envelope in claims[owner]) await storage.MarkAsPublishedAsync(envelope.EventId, "provider-worker-" + owner);
            var retry = await Save(scope.ServiceProvider, "provider retry");
            Assert.Single(await storage.GetUnpublishedMessagesAsync(10, "retry-owner", TimeSpan.FromMinutes(2)));
            await storage.RecordFailureAsync(retry.EventId, "wrong owner", "foreign", 3);
            Assert.Equal(0, (await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == retry.EventId)).RetryCount);
            var before = DateTimeOffset.UtcNow.AddMilliseconds(-1); // Provider timestamps can truncate sub-microsecond ticks.
            await storage.RecordFailureAsync(retry.EventId, new string('x', 3000), "retry-owner", 3);
            var failed = await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == retry.EventId);
            Assert.Equal(1, failed.RetryCount);
            Assert.Equal(2000, failed.LastError!.Length);
            Assert.Null(failed.LeaseOwner);
            Assert.True(failed.LeaseExpiresAt >= before.AddSeconds(30));
            Assert.Empty(await storage.GetUnpublishedMessagesAsync(10, "retry-owner", TimeSpan.FromMinutes(2)));
            for (var attempt = 2; attempt <= 3; attempt++)
            {
                var expired = DateTimeOffset.UtcNow.AddMinutes(-1);
                await db.Set<OutboxMessage>().Where(x => x.Id == retry.EventId).ExecuteUpdateAsync(s => { s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)expired); });
                Assert.Single(await storage.GetUnpublishedMessagesAsync(10, "retry-owner", TimeSpan.FromMinutes(2)));
                await storage.RecordFailureAsync(retry.EventId, "attempt " + attempt, "retry-owner", 3);
            }
            Assert.Equal(3, Assert.Single(await admin.GetDeadLettersAsync(10)).RetryCount);
            Assert.Empty(await storage.GetUnpublishedMessagesAsync(10, "retry-owner", TimeSpan.FromMinutes(2)));
            Assert.True(await admin.RequeueAsync(retry.EventId));
            Assert.False(await admin.RequeueAsync(retry.EventId));
            Assert.Equal(retry.Payload, Assert.Single(await storage.GetUnpublishedMessagesAsync(10, "retry-owner", TimeSpan.FromMinutes(2))).Payload);
            await storage.MarkAsPublishedAsync(retry.EventId, "retry-owner");
            Assert.False(await admin.RequeueAsync(retry.EventId));
            var stale = await Save(scope.ServiceProvider, "provider stale");
            Assert.Single(await storage.GetUnpublishedMessagesAsync(1, "old-owner", TimeSpan.FromMinutes(2)));
            Assert.True(await storage.TryRenewLeaseAsync(stale.EventId, "old-owner", TimeSpan.FromMinutes(2)));
            Assert.False(await storage.TryRenewLeaseAsync(stale.EventId, "foreign", TimeSpan.FromMinutes(2)));
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                var expired = DateTimeOffset.UtcNow.AddMinutes(-1);
                await db.Set<OutboxMessage>().Where(x => x.Id == stale.EventId).ExecuteUpdateAsync(s => { s.SetProperty(x => x.LeaseExpiresAt, (DateTimeOffset?)expired); });
                Assert.False(await storage.TryRenewLeaseAsync(stale.EventId, "old-owner", TimeSpan.FromMinutes(2)));
                var recovered = await storage.RecoverStaleLeasesAsync("new-owner", TimeSpan.FromMinutes(2), 3);
                Assert.Equal(attempt < 3 ? 1 : 0, recovered.Count);
                await storage.MarkAsPublishedAsync(stale.EventId, "old-owner");
                Assert.False((await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == stale.EventId)).IsPublished);
            }
            Assert.Equal(stale.EventId, Assert.Single(await admin.GetDeadLettersAsync(10)).Envelope.EventId);
            Assert.True(await admin.RequeueAsync(stale.EventId));
            foreach (var envelope in envelopes.TakeLast(2)) await offsets.MarkEventAsProcessedAsync("provider.concurrent", envelope.EventId, 2);
            Assert.Equal(2, (await offsets.GetProcessedEventIdsAsync("provider.concurrent")).Count);
            // Head increment, inserted log, and checkpoint must all roll back with an outer transaction.
            var final = await Save(scope.ServiceProvider, "provider outer rollback");
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                Assert.Equal(12, await logs.AppendEventAsync(final));
                await offsets.UpdateLastProcessedOffsetAsync("provider.rollback", 12);
                await tx.RollbackAsync();
            }
            Assert.Equal(0, await offsets.GetLastProcessedOffsetAsync("provider.rollback"));
            Assert.Equal(11, (await db.Set<EventLogPosition>().AsNoTracking().SingleAsync()).LastSequenceNumber);
            Assert.Equal(12, await logs.AppendEventAsync(final));
            Assert.Equal(12, await logs.AppendEventAsync(final));
        }
    }

    private static async Task<EventEnvelope> Save(IServiceProvider services, string text)
    {
        var db = services.GetRequiredService<StorageDb>();
        var message = new Message { Text = text };
        await using var tx = await db.Database.BeginTransactionAsync();
        await services.GetRequiredService<IEventPublisher>().PublishAsync(message, new EfTransactionContext(tx));
        await tx.CommitAsync();
        // Read exactly what this provider stored; PostgreSQL/MySQL canonicalize timestamp precision.
        var row = await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == message.EventId);
        return new EventEnvelope { EventId = row.Id, EventName = row.EventName, EventVersion = row.EventVersion,
            TypeName = row.TypeName, Payload = row.Payload, Timestamp = row.CreatedAt };
    }
    public sealed record Message : IIntegrationEvent
    {
        public Guid EventId { get; init; } = Guid.NewGuid();
        public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
        public string Text { get; init; } = "";
    }
    public sealed class BusinessRow { public Guid Id { get; set; } public string Value { get; set; } = ""; }
    public sealed class StorageDb(DbContextOptions<StorageDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            model.ApplyErpMessagingSchema();
            model.Entity<BusinessRow>().HasKey(x => x.Id);
        }
    }
    private sealed class Fixture(SqliteConnection connection, ServiceProvider services) : IAsyncDisposable
    {
        public ServiceProvider Services { get; } = services;
        public static async Task<Fixture> Create()
        {
            var connection = new SqliteConnection($"Data Source=ef10-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False;Default Timeout=1");
            await connection.OpenAsync();
            var services = new ServiceCollection().AddLogging();
            services.AddScoped<StorageDb>(_ => new(new DbContextOptionsBuilder<StorageDb>().UseSqlite(connection.ConnectionString).Options));
            services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<StorageDb>());
            services.AddEf10MessagingStorage<StorageDb>();
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            await using var scope = provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<StorageDb>().Database.EnsureCreatedAsync(); // Test-owned SQLite only.
            return new Fixture(connection, provider);
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); await connection.DisposeAsync(); }
    }
}
