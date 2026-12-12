using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class TransactionalMessagingTests
{
    [Fact]
    public async Task ActualPublisherKeepsBusinessAndConcreteOutboxPayloadAtomic()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<OberstoneDbContext>(_ => new MessagingTestDb(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(connection).Options));
        services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<OberstoneDbContext>());
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await db.Database.EnsureCreatedAsync(); // Test-owned memory database only.
        var store = new ModuleStore<TestMarker>(db, scope.ServiceProvider.GetRequiredService<IEventPublisher>(), new HttpContextAccessor());
        var tenant = Guid.NewGuid();
        var rejected = new Message { TenantId = tenant, Text = "must roll back" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.WriteAsync<int>(async ct =>
        {
            store.Add(new TestEffect { Id = Guid.NewGuid(), Value = "rollback" });
            await store.PublishAsync(rejected, ct);
            throw new InvalidOperationException("Business validation failed.");
        }));
        db.ChangeTracker.Clear();
        Assert.Empty(await db.Set<TestEffect>().ToListAsync());
        Assert.Equal(0L, await CountOutbox(connection));

        await store.WriteAsync(async ct =>
        {
            store.Add(new TestEffect { Id = Guid.NewGuid(), Value = "committed" });
            await store.PublishAsync(new Message { TenantId = tenant, Text = "complete concrete payload" }, ct);
            return true;
        });
        Assert.Single(await db.Set<TestEffect>().ToListAsync());
        Assert.Equal(1L, await CountOutbox(connection));
        // The persisted CLR type must be the concrete event, not IIntegrationEvent.
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT TypeName FROM __Erp_OutboxMessages";
        var typeName = Convert.ToString(await command.ExecuteScalarAsync());
        Assert.Contains(nameof(Message), typeName);
        Assert.DoesNotContain("IIntegrationEvent,", typeName);
    }

    [Fact]
    public async Task HandlerEffectAndReceiptRollbackTogetherAndDuplicateIsNoOp()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new MessagingTestDb(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var effect = new TestHandler(db) { Fail = true };
        var reliable = new ReliableHandler<Message, TestHandler>(effect, db);
        var message = new Message { TenantId = Guid.NewGuid(), Text = "durable effect" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => reliable.HandleAsync(message));
        db.ChangeTracker.Clear();
        Assert.Empty(await db.Set<TestEffect>().ToListAsync());
        Assert.Empty(await db.Set<SetupEventReceipt>().ToListAsync());
        effect.Fail = false;
        await reliable.HandleAsync(message);
        await reliable.HandleAsync(message);
        Assert.Single(await db.Set<TestEffect>().ToListAsync());
        Assert.Single(await db.Set<SetupEventReceipt>().ToListAsync());
        Assert.Equal(2, effect.Calls); // Failed attempt + successful attempt, not the duplicate.
    }

    [Fact]
    public async Task DuplicateEventIdentityCannotChangeTenantOrPayload()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new MessagingTestDb(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var effect = new TestHandler(db);
        var reliable = new ReliableHandler<Message, TestHandler>(effect, db);
        var original = new Message { TenantId = Guid.NewGuid(), Text = "original" };
        await reliable.HandleAsync(original);
        await Assert.ThrowsAsync<InvalidOperationException>(() => reliable.HandleAsync(original with { TenantId = Guid.NewGuid() }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reliable.HandleAsync(original with { Text = "altered" }));
        Assert.Equal(1, effect.Calls);
        Assert.Single(await db.Set<TestEffect>().ToListAsync());
        Assert.Equal(64, (await db.Set<SetupEventReceipt>().SingleAsync()).PayloadHash.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AuthenticatedWriteCannotReassignAnOriginallyForeignRow(bool publishBeforeSave)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new MessagingTestDb(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        var foreign = new TestEffect { Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), Value = "foreign" };
        db.Add(foreign); await db.SaveChangesAsync();
        var originalTenant = foreign.TenantId;
        var http = ScopedContext(tenant, company);
        var store = new ModuleStore<TestMarker>(db, null!, http);
        await Assert.ThrowsAsync<OberstoneERP.Setup.ApiException>(() => store.WriteAsync(async ct =>
        {
            foreign.TenantId = tenant; foreign.CompanyId = company;
            if (publishBeforeSave) await store.PublishAsync(new Message { TenantId = tenant }, ct);
            await store.SaveChangesAsync(ct); return true;
        }));
        Assert.Equal(originalTenant, (await db.Set<TestEffect>().SingleAsync()).TenantId);
    }

    [Fact]
    public async Task AuthenticatedPublisherCannotCrossTenantScope()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new MessagingTestDb(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var store = new ModuleStore<TestMarker>(db, null!, ScopedContext(Guid.NewGuid(), Guid.NewGuid()));
        var exception = await Assert.ThrowsAsync<OberstoneERP.Setup.ApiException>(() => store.WriteAsync(async ct =>
        {
            await store.PublishAsync(new Message { TenantId = Guid.NewGuid() }, ct); return true;
        }));
        Assert.Equal(403, exception.Status);
        Assert.Equal("CrossTenantEvent", exception.Code);
        Assert.Equal(0L, await CountOutbox(connection));
    }

    private static HttpContextAccessor ScopedContext(Guid tenant, Guid company)
    {
        var context = new DefaultHttpContext { User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new("tenant_id", tenant.ToString()), new("company_id", company.ToString()), new("user_id", Guid.NewGuid().ToString())], "test")) };
        var accessor = new HttpContextAccessor { HttpContext = context };
        context.RequestServices = new ServiceCollection().AddSingleton<OberstoneERP.Setup.IRequestScope>(new ClaimRequestScope(accessor)).BuildServiceProvider();
        return accessor;
    }

    [Fact]
    public async Task NativeSqliteVersionIsPatched()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version()";
        var version = Version.Parse(Convert.ToString(await command.ExecuteScalarAsync())!);
        Assert.True(version >= new Version(3, 50, 2), $"Unpatched native SQLite {version}");
    }

    private static async Task<long> CountOutbox(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM __Erp_OutboxMessages";
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }
    public sealed class TestMarker { }
    public sealed class TestEffect { public Guid Id { get; set; } public Guid TenantId { get; set; } public Guid CompanyId { get; set; } public string Value { get; set; } = ""; }
    public sealed record Message : IIntegrationEvent
    {
        public Guid EventId { get; init; } = Guid.NewGuid();
        public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
        public Guid TenantId { get; init; }
        public string Text { get; init; } = "";
    }
    public sealed class TestHandler(OberstoneDbContext db) : IIntegrationEventHandler<Message>
    {
        public int Calls { get; private set; }
        public bool Fail { get; set; }
        public async Task HandleAsync(Message @event, CancellationToken cancellationToken = default)
        {
            Calls++;
            db.Add(new TestEffect { Id = Guid.NewGuid(), Value = @event.Text });
            await db.SaveChangesAsync(cancellationToken);
            if (Fail) throw new InvalidOperationException("Effect failed before receipt.");
        }
    }
    private sealed class MessagingTestDb(DbContextOptions<OberstoneDbContext> options) : OberstoneDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            model.ApplyErpMessagingSchema();
            model.Entity<TestEffect>().HasKey(x => x.Id);
            model.Entity<SetupEventReceipt>(row =>
            {
                row.ToTable("__Setup_EventReceipts");
                row.HasKey(x => new { x.Consumer, x.Effect, x.EventId });
            });
        }
    }
}
