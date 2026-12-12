extern alias erp;

using System.Globalization;
using System.Security.Claims;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using Npgsql;
using OberstoneERP.Setup;
using Xunit;
using RootDbContext = erp::OberstoneERP.OberstoneDbContext;
using RootDatabaseExtensions = erp::OberstoneERP.Data.OberstoneDatabaseExtensions;
using RootMessagingStorageRegistration = erp::OberstoneERP.Infrastructure.Setup.Ef10MessagingStorageRegistration;
using RootModuleStore = erp::OberstoneERP.Infrastructure.Setup.ModuleStore<OberstoneERP.Tests.ProviderDatabaseTests.TestMarker>;
using RootReliableHandler = erp::OberstoneERP.Infrastructure.Setup.ReliableHandler<OberstoneERP.Tests.ProviderDatabaseTests.ProbeMessage, OberstoneERP.Tests.ProviderDatabaseTests.ProbeHandler>;
using RootEventReceipt = erp::OberstoneERP.Infrastructure.Setup.SetupEventReceipt;
using RootClaimRequestScope = erp::OberstoneERP.Infrastructure.Setup.ClaimRequestScope;

namespace OberstoneERP.Tests;

/// <summary>
/// Opt-in, real production-provider verification. Parent owns provisioning and cleanup.
/// Never reads application configuration, starts the host, deletes a database, or retries DDL.
/// Each provider needs its own initially empty disposable database; use a fresh GUID on reruns.
/// </summary>
public sealed class ProviderDatabaseTests
{
    private const string DatabasePrefix = "OberstoneSetupTests_";

    public sealed class ProviderFactAttribute : FactAttribute
    {
        public ProviderFactAttribute(string environmentVariable)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(environmentVariable)))
                Skip = $"Parent-owned ephemeral database not supplied: {environmentVariable}.";
        }
    }

    [ProviderFact("OBERSTONE_TEST_SQLSERVER")]
    public Task SqlServerEntireRootSchemaAndTransactionalInvariants() => VerifyProvider("SqlServer", "OBERSTONE_TEST_SQLSERVER");

    [ProviderFact("OBERSTONE_TEST_POSTGRESQL")]
    public Task PostgreSqlEntireRootSchemaAndTransactionalInvariants() => VerifyProvider("PostgreSql", "OBERSTONE_TEST_POSTGRESQL");

    [ProviderFact("OBERSTONE_TEST_MYSQL")]
    public Task MySql80EntireRootSchemaAndTransactionalInvariants() => VerifyProvider("MySql", "OBERSTONE_TEST_MYSQL");

    [Fact]
    public void DedicatedDatabaseGuardFailsClosedWithoutOpeningAnyConnection()
    {
        foreach (var name in new[] { "", "OberstoneERP", "master", "postgres", "mysql", DatabasePrefix,
            DatabasePrefix + "not-a-guid", DatabasePrefix + Guid.Empty.ToString("N"),
            DatabasePrefix + Guid.NewGuid().ToString("N") + "_extra",
            " " + DatabasePrefix + Guid.NewGuid().ToString("N"),
            "oberstonesetuptests_" + Guid.NewGuid().ToString("N") })
        {
            Assert.Throws<InvalidOperationException>(() => VerifyDedicatedConnection("SqlServer", new SqlConnectionStringBuilder { DataSource = "unused", InitialCatalog = name }.ConnectionString));
            Assert.Throws<InvalidOperationException>(() => VerifyDedicatedConnection("PostgreSql", new NpgsqlConnectionStringBuilder { Host = "unused", Database = name }.ConnectionString));
            Assert.Throws<InvalidOperationException>(() => VerifyDedicatedConnection("MySql", new MySqlConnectionStringBuilder { Server = "unused", Database = name }.ConnectionString));
        }
        foreach (var format in new[] { "N", "D" })
        {
            var name = DatabasePrefix + Guid.NewGuid().ToString(format);
            Assert.Equal(name, VerifyDedicatedConnection("SqlServer", $"Server=unused;Database={name}"));
            Assert.Equal(name, VerifyDedicatedConnection("PostgreSql", $"Host=unused;Database={name}"));
            Assert.Equal(name, VerifyDedicatedConnection("MySql", $"Server=unused;Database={name}"));
            Assert.Throws<InvalidOperationException>(() => VerifyDedicatedConnection("SqlServer", $"Server=unused;Database={name};AttachDbFilename=C:\\application.mdf"));
        }
        Assert.Throws<InvalidOperationException>(() => VerifyDedicatedConnection("SqlServer", ""));
        Assert.Throws<InvalidOperationException>(() => VerifyDedicatedConnection("Unknown", "Database=" + DatabasePrefix + Guid.NewGuid().ToString("N")));
    }

    private static string VerifyDedicatedConnection(string provider, string connection)
    {
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("An explicit parent-owned test connection is required.");
        string name;
        switch (provider)
        {
            case "SqlServer":
                var sql = new SqlConnectionStringBuilder(connection);
                if (!string.IsNullOrEmpty(sql.AttachDBFilename)) throw new InvalidOperationException("Attached application files are forbidden.");
                name = sql.InitialCatalog;
                break;
            case "PostgreSql": name = new NpgsqlConnectionStringBuilder(connection).Database ?? ""; break;
            case "MySql": name = new MySqlConnectionStringBuilder(connection).Database; break;
            default: throw new InvalidOperationException("Unknown test provider.");
        }
        var suffix = name.StartsWith(DatabasePrefix, StringComparison.Ordinal) ? name[DatabasePrefix.Length..] : "";
        if (!(Guid.TryParseExact(suffix, "N", out var id) || Guid.TryParseExact(suffix, "D", out id)) || id == Guid.Empty)
            throw new InvalidOperationException("Refusing database access: database must be exactly OberstoneSetupTests_ followed by a nonempty N/D GUID.");
        return name;
    }

    private static DbContextOptions<RootDbContext> Options(string provider, string connection)
    {
        VerifyDedicatedConnection(provider, connection); // Before provider configuration or any database operation.
        var options = new DbContextOptionsBuilder<RootDbContext>();
        switch (provider)
        {
            case "SqlServer": RootDatabaseExtensions.UseOberstoneSqlServer(options, connection); break;
            case "PostgreSql": RootDatabaseExtensions.UseOberstonePostgreSql(options, connection); break;
            case "MySql": RootDatabaseExtensions.UseOberstoneMySql(options, connection, new MySqlServerVersion(new Version(8, 0, 36))); break;
            default: throw new InvalidOperationException("Unknown test provider.");
        }
        // Exact failing SQL is useful to the parent for legacy FK/cascade/index DDL diagnostics.
        // Do not enable sensitive-data logging or print the connection string.
        options.LogTo(Console.WriteLine, [RelationalEventId.CommandError]);
        return options.Options;
    }

    private static async Task VerifyProvider(string providerName, string environmentVariable)
    {
        var connection = Environment.GetEnvironmentVariable(environmentVariable)
            ?? throw new InvalidOperationException("The parent-owned connection disappeared after discovery.");
        var options = Options(providerName, connection);
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<RootDbContext>(_ => new ProviderProbeDb(options));
        services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<RootDbContext>());
        RootMessagingStorageRegistration.AddEf10MessagingStorage<RootDbContext>(services);
        await using var provider = services.BuildServiceProvider();
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RootDbContext>();
            VerifyDedicatedConnection(providerName, db.Database.GetConnectionString()!); // Immediately before EnsureCreated.
            Assert.True(await db.Database.EnsureCreatedAsync(), "Expected an initially empty parent-owned database; never reuse application or prior test schemas.");
            await VerifyPhysicalSchema(db);
            await VerifyPublisher(db, scope.ServiceProvider.GetRequiredService<IEventPublisher>(), scope.ServiceProvider.GetRequiredService<IEventSerializer>());
        }
        await VerifyHandler(options);
        await VerifyScopeAndConcurrency(options);
        await VerifyOverlappingPredicate(options, providerName);
    }

    private static async Task VerifyPhysicalSchema(RootDbContext db)
    {
        var tables = db.Model.GetRelationalModel().Tables.ToArray();
        Assert.True(tables.Length > 100, "The probe must augment the complete root model, not replace it with a small test model.");
        Assert.Contains(tables, t => t.Name == "__Erp_OutboxMessages");
        Assert.Contains(tables, t => t.Name == "__Setup_EventReceipts");
        var sql = db.GetService<ISqlGenerationHelper>();
        await db.Database.OpenConnectionAsync();
        foreach (var table in tables)
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"SELECT * FROM {sql.DelimitIdentifier(table.Name, table.Schema)} WHERE 1 = 0";
            await using var reader = await command.ExecuteReaderAsync();
            foreach (var column in table.Columns) Assert.True(reader.GetOrdinal(column.Name) >= 0);
        }
    }

    private static async Task VerifyPublisher(RootDbContext db, IEventPublisher publisher, IEventSerializer serializer)
    {
        var store = new RootModuleStore(db, publisher, new HttpContextAccessor());
        var tenant = Guid.NewGuid();
        var rejected = new ProbeMessage { TenantId = tenant, Text = "rollback-concrete-" + Guid.NewGuid().ToString("N") };
        var before = await OutboxCount(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.WriteAsync<int>(async ct =>
        {
            store.Add(NewProbe(tenant, Guid.NewGuid(), rejected.Text));
            await store.PublishAsync(rejected, ct);
            await store.SaveChangesAsync(ct); // Force both effects to SQL before throwing.
            throw new InvalidOperationException("Rejected after persisted business/outbox writes.");
        }));
        Assert.Empty(await db.Set<ProviderProbe>().Where(x => x.Value == rejected.Text).ToListAsync());
        Assert.Equal(before, await OutboxCount(db));
        var accepted = rejected with { EventId = Guid.NewGuid(), Text = "committed-concrete-visible Ω \"quoted\" \\ slash-" + Guid.NewGuid().ToString("N") };
        await store.WriteAsync(async ct =>
        {
            store.Add(NewProbe(tenant, Guid.NewGuid(), accepted.Text));
            await store.PublishAsync(accepted, ct);
            return true;
        });
        db.ChangeTracker.Clear();
        Assert.Single(await db.Set<ProviderProbe>().Where(x => x.Value == accepted.Text).ToListAsync());
        Assert.Equal(before + 1, await OutboxCount(db));
        // Read actual stored columns, not a mock publisher or an in-memory event.
        var sql = db.GetService<ISqlGenerationHelper>();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"SELECT * FROM {sql.DelimitIdentifier("__Erp_OutboxMessages")}";
        await using var reader = await command.ExecuteReaderAsync();
        var found = false;
        while (await reader.ReadAsync())
        {
            var typeName = reader.GetString(reader.GetOrdinal("TypeName"));
            if (!typeName.Contains(nameof(ProbeMessage), StringComparison.Ordinal)) continue;
            // Package 1.0.1 IEventSerializer documents GZip-compressed JSON bytes.
            // Use the actual registered serializer, preserving its wire format/options.
            var compressedPayload = Assert.IsType<byte[]>(reader.GetValue(reader.GetOrdinal("Payload")));
            var persisted = serializer.DeserializePayload<ProbeMessage>(compressedPayload);
            Assert.NotNull(persisted);
            if (persisted.EventId != accepted.EventId) continue;
            Assert.False(found, "A concrete event identity must occur in exactly one outbox row.");
            found = true;
            Assert.Contains(nameof(ProbeMessage), typeName);
            Assert.DoesNotContain("IIntegrationEvent,", typeName);
            Assert.Equal(accepted.Text, persisted.Text);
            Assert.Equal(accepted.TenantId, persisted.TenantId);
            Assert.Equal(accepted.EventId, persisted.EventId);
            Assert.Equal(accepted.Timestamp, persisted.Timestamp);
        }
        Assert.True(found, "Concrete event text, identity and tenant must survive outbox serialization.");
    }

    private static async Task VerifyHandler(DbContextOptions<RootDbContext> options)
    {
        await using var db = new ProviderProbeDb(options);
        var inner = new ProbeHandler(db) { Fail = true };
        var reliable = new RootReliableHandler(inner, db);
        var message = new ProbeMessage { TenantId = Guid.NewGuid(), Text = "handler-" + Guid.NewGuid().ToString("N") };
        await Assert.ThrowsAsync<InvalidOperationException>(() => reliable.HandleAsync(message));
        Assert.Empty(await db.Set<ProviderProbe>().Where(x => x.Value == message.Text).ToListAsync());
        Assert.Empty(await db.Set<RootEventReceipt>().Where(x => x.EventId == message.EventId).ToListAsync());
        inner.Fail = false;
        await reliable.HandleAsync(message);
        await reliable.HandleAsync(message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => reliable.HandleAsync(message with { Text = "changed" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reliable.HandleAsync(message with { TenantId = Guid.NewGuid() }));
        db.ChangeTracker.Clear();
        Assert.Single(await db.Set<ProviderProbe>().Where(x => x.Value == message.Text).ToListAsync());
        var receipt = await db.Set<RootEventReceipt>().SingleAsync(x => x.EventId == message.EventId);
        Assert.Equal(message.TenantId, receipt.TenantId);
        Assert.Equal(64, receipt.PayloadHash.Length);
        Assert.Equal(TimeSpan.Zero, receipt.ProcessedAt.Offset);
        Assert.Equal(2, inner.Calls); // Failed effect + successful effect; duplicates never call the handler.
    }

    private static async Task VerifyScopeAndConcurrency(DbContextOptions<RootDbContext> options)
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        var timestamp = new DateTimeOffset(2026, 6, 8, 12, 13, 14, TimeSpan.Zero); // Whole seconds round-trip on all providers.
        var owned = NewProbe(tenant, company, "canonical-guid");
        owned.Id = Guid.ParseExact("01234567-89ab-4cde-8fab-0123456789ab", "D");
        owned.Timestamp = timestamp; owned.Version = (long)int.MaxValue + 42;
        var foreignTenant = NewProbe(Guid.NewGuid(), company, "foreign-tenant");
        var foreignCompany = NewProbe(tenant, Guid.NewGuid(), "foreign-company");
        await using (var seed = new ProviderProbeDb(options))
        {
            seed.AddRange(owned, foreignTenant, foreignCompany);
            await seed.SaveChangesAsync();
        }
        await using var first = new ProviderProbeDb(options);
        await using var stale = new ProviderProbeDb(options);
        using var requestServices = ScopedHttp(tenant, company, out var http);
        var firstStore = new RootModuleStore(first, null!, http);
        Assert.Single(await firstStore.Query<ProviderProbe>().Where(x => x.Value == "canonical-guid" || x.Value.StartsWith("foreign-")).ToListAsync());
        var a = await firstStore.Query<ProviderProbe>().SingleAsync(x => x.Id == owned.Id);
        var b = await stale.Set<ProviderProbe>().SingleAsync(x => x.Id == owned.Id);
        Assert.Equal(owned.Id.ToString("D"), a.Id.ToString("D"));
        Assert.Equal(timestamp, a.Timestamp);
        Assert.Equal(TimeSpan.Zero, a.Timestamp.Offset);
        var etagContext = new DefaultHttpContext();
        Api.SetEtag(etagContext, a.Version);
        Assert.Equal("\"" + a.Version.ToString(CultureInfo.InvariantCulture) + "\"", etagContext.Response.Headers.ETag.ToString());
        etagContext.Request.Headers.IfMatch = etagContext.Response.Headers.ETag;
        Api.RequireVersion(etagContext, a.Version);
        await firstStore.WriteAsync(ct => { a.Version++; a.Value = "winner"; return Task.FromResult(true); });
        Assert.Equal(412, Assert.Throws<ApiException>(() => Api.RequireVersion(etagContext, a.Version)).Status);
        var staleStore = new RootModuleStore(stale, null!, http);
        var error = await Assert.ThrowsAsync<ApiException>(() => staleStore.WriteAsync(ct =>
        {
            b.Version++; b.Value = "must-not-persist"; return Task.FromResult(true);
        }));
        Assert.Equal(412, error.Status);
        await using var verify = new ProviderProbeDb(options);
        var persisted = await verify.Set<ProviderProbe>().SingleAsync(x => x.Id == owned.Id);
        Assert.Equal("winner", persisted.Value);
        Assert.Equal(owned.Version + 1, persisted.Version);
        var foreign = await first.Set<ProviderProbe>().SingleAsync(x => x.Id == foreignTenant.Id);
        var denied = await Assert.ThrowsAsync<ApiException>(() => firstStore.WriteAsync(ct =>
        {
            foreign.TenantId = tenant; foreign.Value = "must-not-reassign"; return Task.FromResult(true);
        }));
        Assert.Equal(403, denied.Status);
        Assert.Equal(foreignTenant.TenantId, (await verify.Set<ProviderProbe>().AsNoTracking().SingleAsync(x => x.Id == foreignTenant.Id)).TenantId);
        Assert.Throws<InvalidOperationException>(() => firstStore.Query<RootEventReceipt>());
    }

    private static async Task VerifyOverlappingPredicate(DbContextOptions<RootDbContext> options, string providerName)
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var guardId = Guid.NewGuid();
        await using (var seed = new ProviderProbeDb(options))
        {
            seed.Add(new SeedGuard { Id = guardId, TenantId = tenant, CompanyId = company, Version = 1 });
            await seed.SaveChangesAsync();
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var bothRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = 0;
        async Task<bool> Attempt(string label)
        {
            var services = new ServiceCollection().AddLogging();
            services.AddScoped<RootDbContext>(_ => new ProviderProbeDb(options));
            services.AddReliableErpMessaging(config => config.UseEntityFrameworkCore<RootDbContext>());
            RootMessagingStorageRegistration.AddEf10MessagingStorage<RootDbContext>(services);
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<RootDbContext>();
            var store = new RootModuleStore(db, scope.ServiceProvider.GetRequiredService<IEventPublisher>(), new HttpContextAccessor());
            var guard = await db.Set<SeedGuard>().SingleAsync(x => x.Id == guardId, timeout.Token);
            try
            {
                return await store.WriteAsync(async ct =>
                {
                    // Overlapping intervals, not merely two writes to the same existing row.
                    var overlaps = await store.Query<ProviderProbe>().AnyAsync(x => x.TenantId == tenant && x.CompanyId == company && x.Approved && x.Start < 20 && x.End > 10, ct);
                    Assert.False(overlaps); // Both competitors must have observed the empty predicate.
                    if (Interlocked.Increment(ref ready) == 2) bothRead.TrySetResult();
                    await bothRead.Task.WaitAsync(ct);
                    guard.Version++; // Shared optimistic guard protects newly inserted rows.
                    store.Add(new ProviderProbe { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Value = label, Approved = true, Start = 10, End = 20, Version = 1, Timestamp = DateTimeOffset.UtcNow });
                    await store.PublishAsync(new ProbeMessage { TenantId = tenant, Text = label }, ct);
                    return true;
                }, timeout.Token);
            }
            catch (Exception error) when (ExpectedCompetingWriteFailure(error, providerName)) { return false; }
        }
        await using var baseline = new ProviderProbeDb(options);
        var count = await OutboxCount(baseline);
        var outcomes = await Task.WhenAll(Attempt("slot-A-" + tenant.ToString("N")), Attempt("slot-B-" + tenant.ToString("N")));
        Assert.Equal(1, outcomes.Count(x => x));
        await using var verify = new ProviderProbeDb(options);
        Assert.Single(await verify.Set<ProviderProbe>().Where(x => x.TenantId == tenant && x.Approved).ToListAsync());
        Assert.Equal(2L, (await verify.Set<SeedGuard>().SingleAsync(x => x.Id == guardId)).Version);
        Assert.Equal(count + 1, await OutboxCount(verify)); // Losing source changes cannot fabricate outbox effects.
    }

    private static bool ExpectedCompetingWriteFailure(Exception error, string provider)
    {
        if (error is ApiException { Status: 412 } || error is DbUpdateConcurrencyException) return true;
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (provider == "SqlServer" && current is SqlException sql && sql.Number is 1205 or 3960 or 41302 or 41305 or 41325) return true;
            if (provider == "PostgreSql" && current is PostgresException pg && pg.SqlState is "40001" or "40P01") return true;
            if (provider == "MySql" && current is MySqlException mysql && mysql.Number is 1213 or 1205) return true;
        }
        return false; // Never hide translation errors, DDL failures, timeouts or unexpected exceptions.
    }

    private static async Task<long> OutboxCount(RootDbContext db)
    {
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM " + db.GetService<ISqlGenerationHelper>().DelimitIdentifier("__Erp_OutboxMessages");
        if (db.Database.CurrentTransaction is not null) command.Transaction = db.Database.CurrentTransaction.GetDbTransaction();
        return Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static ServiceProvider ScopedHttp(Guid tenant, Guid company, out HttpContextAccessor http)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("tenant_id", tenant.ToString("D")), new Claim("company_id", company.ToString("D")), new Claim("user_id", Guid.NewGuid().ToString("D"))], "provider-test")) };
        http = new HttpContextAccessor { HttpContext = context };
        var services = new ServiceCollection().AddSingleton<IRequestScope>(new RootClaimRequestScope(http)).BuildServiceProvider();
        context.RequestServices = services;
        return services;
    }

    private static ProviderProbe NewProbe(Guid tenant, Guid company, string value) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Value = value, Version = 1, Timestamp = DateTimeOffset.UtcNow
    };

    public sealed class TestMarker { }
    public sealed class ProviderProbe
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public Guid CompanyId { get; set; }
        public string Value { get; set; } = "";
        public long Version { get; set; }
        public DateTimeOffset Timestamp { get; set; }
        public bool Approved { get; set; }
        public int Start { get; set; }
        public int End { get; set; }
    }
    public sealed class SeedGuard
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public Guid CompanyId { get; set; }
        public long Version { get; set; }
    }
    public sealed record ProbeMessage : IIntegrationEvent
    {
        public Guid EventId { get; init; } = Guid.NewGuid();
        public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
        public Guid TenantId { get; init; }
        public string Text { get; init; } = "";
    }
    public sealed class ProbeHandler(RootDbContext db) : IIntegrationEventHandler<ProbeMessage>
    {
        public int Calls { get; private set; }
        public bool Fail { get; set; }
        public async Task HandleAsync(ProbeMessage message, CancellationToken cancellationToken = default)
        {
            Calls++;
            db.Add(NewProbe(message.TenantId, Guid.NewGuid(), message.Text));
            await db.SaveChangesAsync(cancellationToken);
            if (Fail) throw new InvalidOperationException("Effect saved, but receipt must roll back.");
        }
    }
    private sealed class ProviderProbeDb(DbContextOptions<RootDbContext> options) : RootDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            base.OnModelCreating(model); // All actual module, setup, receipt and messaging mappings.
            model.Entity<ProviderProbe>(row =>
            {
                row.ToTable("__ProviderTests_Probes"); row.HasKey(x => x.Id);
                row.Property(x => x.Value).HasMaxLength(200);
                row.Property(x => x.Version).IsConcurrencyToken();
                row.HasIndex(x => new { x.TenantId, x.CompanyId, x.Approved, x.Start, x.End });
            });
            model.Entity<SeedGuard>(row =>
            {
                row.ToTable("__ProviderTests_SeedGuards"); row.HasKey(x => x.Id);
                row.Property(x => x.Version).IsConcurrencyToken();
            });
        }
    }
}
