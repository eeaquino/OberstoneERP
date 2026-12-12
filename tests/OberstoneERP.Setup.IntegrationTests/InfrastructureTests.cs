using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class InfrastructureTests
{
    [Theory]
    [InlineData("SqlServer")]
    [InlineData("PostgreSql")]
    [InlineData("MySql")]
    [InlineData("Sqlite")]
    public void EntireApplicationModelGeneratesSchemaWithoutApplicationDatabaseAccess(string provider)
    {
        var options = new DbContextOptionsBuilder<OberstoneDbContext>();
        switch (provider)
        {
            case "SqlServer": options.UseSqlServer("Server=unused;Database=SchemaOnly;Integrated Security=true;TrustServerCertificate=true"); break;
            case "PostgreSql": options.UseNpgsql("Host=unused;Database=SchemaOnly;Username=unused;Password=unused"); break;
            case "MySql": options.UseMySql("Server=unused;Database=SchemaOnly;User=unused;Password=unused", new MySqlServerVersion(new Version(8, 0, 36))); break;
            case "Sqlite": options.UseSqlite("Data Source=:memory:"); break;
        }
        using var db = new OberstoneDbContext(options.Options);
        var tables = db.Model.GetEntityTypes().Select(t => t.GetTableName()).ToArray();
        Assert.Contains("__Erp_OutboxMessages", tables);
        Assert.Contains("__Erp_EventLog", tables);
        Assert.Contains("__Setup_EventReceipts", tables);
        Assert.Contains("__Setup_RequestReceipts", tables);
        var sql = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE", sql);
    }

    [Fact]
    public void ModuleStoreRejectsForeignOwnerEntityQueries()
    {
        using var db = new OberstoneDbContext(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite("Data Source=:memory:").Options);
        var store = new ModuleStore<InventoryModuleMarker>(db, new RecordingPublisher(), new HttpContextAccessor());
        Assert.Throws<InvalidOperationException>(() => store.Query<Company>());
    }

    [Fact]
    public async Task ModuleStoreRefusesPublishOutsideTransaction()
    {
        using var db = new OberstoneDbContext(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite("Data Source=:memory:").Options);
        var store = new ModuleStore<InventoryModuleMarker>(db, new RecordingPublisher(), new HttpContextAccessor());
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.PublishAsync(new TestEvent()));
    }

    [Fact]
    public void ScopeCannotBeSuppliedByUntrustedHeaders()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Id"] = Guid.NewGuid().ToString();
        context.Request.Headers["X-Company-Id"] = Guid.NewGuid().ToString();
        var scope = new ClaimRequestScope(new HttpContextAccessor { HttpContext = context });
        Assert.Equal(401, Assert.Throws<ApiException>(() => scope.TenantId).Status);
    }

    // Marker deliberately belongs to tests: querying an implementation entity must be rejected.
    private sealed class InventoryModuleMarker { }
    private sealed record TestEvent : IIntegrationEvent
    {
        public Guid EventId { get; init; } = Guid.NewGuid();
        public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
        public Guid TenantId { get; init; } = Guid.NewGuid();
    }
    private sealed class RecordingPublisher : IEventPublisher
    {
        public Type? PublishedType { get; private set; }
        public Task PublishAsync<TEvent>(TEvent @event, ITransactionContext context, CancellationToken cancellationToken = default) where TEvent : IIntegrationEvent
        { PublishedType = typeof(TEvent); return Task.CompletedTask; }
    }
}
