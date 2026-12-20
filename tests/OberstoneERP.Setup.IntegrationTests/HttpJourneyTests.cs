extern alias erp;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OberstoneERP;
using Xunit;
using ErpProgram = erp::Program;

namespace OberstoneERP.Tests;

public sealed class HttpJourneyTests
{
    [Fact]
    public async Task RealHostBootstrapEnforcesScopePermissionsEtagsAndDurableIdempotency()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/tenants")).StatusCode);
        var body = new { code = "TEST", name = "Test Tenant", timeZoneId = "UTC", locale = "en-US" };
        Assert.Equal((HttpStatusCode)428, (await Request(client, HttpMethod.Post, "/api/v1/tenants", body)).StatusCode);
        using var created = await Request(client, HttpMethod.Post, "/api/v1/tenants", body, "tenant-create");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("\"1\"", created.Headers.ETag?.Tag);
        var original = await created.Content.ReadAsStringAsync();
        var tenant = JsonDocument.Parse(original).RootElement.GetProperty("id").GetGuid();
        Assert.Equal(TestApplication.TenantId, tenant);
        using var replay = await Request(client, HttpMethod.Post, "/api/v1/tenants", body, "tenant-create");
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        Assert.Equal(created.Headers.Location, replay.Headers.Location);
        Assert.Equal(created.Headers.ETag, replay.Headers.ETag);
        Assert.Equal(HttpStatusCode.Forbidden, (await Request(client, HttpMethod.Post, "/api/v1/tenants", body, "tenant-create", apiKey: TestApplication.ReaderKey)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(client, HttpMethod.Post, "/api/v1/tenants", new { code = "OTHER", name = "Other" }, "tenant-create")).StatusCode);
        var update = new { code = "TEST", name = "Updated Tenant", timeZoneId = "UTC", locale = "en-US" };
        var path = $"/api/v1/tenants/{tenant}";
        Assert.Equal((HttpStatusCode)428, (await Request(client, HttpMethod.Put, path, update)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Request(client, HttpMethod.Put, path, update, ifMatch: "W/\"1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Request(client, HttpMethod.Put, path, update, ifMatch: "\"2\"")).StatusCode);
        using var changed = await Request(client, HttpMethod.Put, path, update, "tenant-update", "\"1\"");
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal("\"2\"", changed.Headers.ETag?.Tag);
        using var updateReplay = await Request(client, HttpMethod.Put, path, update, "tenant-update", "\"1\"");
        Assert.Equal(HttpStatusCode.OK, updateReplay.StatusCode);
        Assert.Equal("\"2\"", updateReplay.Headers.ETag?.Tag);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(client, HttpMethod.Put, path, update, "tenant-update", "\"2\"")).StatusCode);

        using var currency = await Request(client, HttpMethod.Post, "/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 }, "currency-create");
        Assert.Equal(HttpStatusCode.Created, currency.StatusCode);
        var currencyId = (await currency.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var company = await Request(client, HttpMethod.Post, "/api/v1/companies", new { id = Guid.NewGuid(), code = "TESTCO", name = "Test Company", defaultCurrencyId = currencyId }, "company-create");
        Assert.Equal(HttpStatusCode.Created, company.StatusCode);
        Assert.Equal(TestApplication.CompanyId, (await company.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        using var scoped = await Request(client, HttpMethod.Get, "/api/v1/companies/options", null);
        Assert.Equal(HttpStatusCode.OK, scoped.StatusCode);
        using var denied = await Request(client, HttpMethod.Get, "/api/v1/companies/options", null, apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    internal static async Task<HttpResponseMessage> Request(HttpClient client, HttpMethod method, string path, object? body,
        string? key = null, string? ifMatch = null, string? apiKey = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Api-Key", apiKey ?? TestApplication.AdminKey);
        // Caller-controlled scope hints must never replace the server-configured identity.
        request.Headers.Add("X-Tenant-Id", Guid.NewGuid().ToString());
        request.Headers.Add("X-Company-Id", Guid.NewGuid().ToString());
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        if (ifMatch is not null) request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
}

internal sealed class TestApplication : WebApplicationFactory<ErpProgram>
{
    internal static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    internal static readonly Guid CompanyId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    internal static readonly Guid UserId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    internal const string AdminKey = "test-only-admin-key-not-a-production-secret-123456789";
    internal const string ReaderKey = "test-only-reader-key-not-a-production-secret-123456789";
    internal const string AccountingReaderKey = "test-only-accounting-reader-without-override-123456789";
    internal const string PartSiteReadKey = "test-only-part-site-read-key-123456789";
    internal const string PartSiteAssignKey = "test-only-part-site-assign-key-123456789";
    internal const string PartSiteEditKey = "test-only-part-site-edit-key-123456789";
    internal const string DeactivatePartKey = "test-only-deactivate-part-key-123456789";
    internal const string EditPartKey = "test-only-edit-part-key-123456789";
    internal const string ArchivePartKey = "test-only-archive-part-key-123456789";
    internal const string ClonePartKey = "test-only-clone-part-key-123456789";
    internal const string CreateBarcodeKey = "test-only-create-barcode-key-123456789";
    internal const string EditBarcodeKey = "test-only-edit-barcode-key-123456789";
    private readonly SqliteConnection keeper;
    private readonly string connectionString;
    public TestApplication(Guid? sharedDatabaseId = null)
    {
        // Only test-owned named-memory databases; an external keeper can preserve one across host recreation.
        connectionString = $"Data Source=SetupTest-{sharedDatabaseId ?? Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        keeper = new SqliteConnection(connectionString);
        keeper.Open();
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Tests need no Windows EventLog write privilege and do not alter machine logging ACLs.
        builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole()
            .AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning)
            .AddFilter("Microsoft.EntityFrameworkCore.Model", LogLevel.Error)
            .AddFilter("Microsoft.AspNetCore", LogLevel.Warning));
        builder.UseContentRoot(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../OberstoneERP")));
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["Database:Provider"] = "SQLite", ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["Messaging:FailOnCatchUpError"] = "true", ["Messaging:OutboxPollingMilliseconds"] = "100"
            };
            AddIdentity(values, 0, AdminKey, "*");
            AddIdentity(values, 1, ReaderKey, "scope.tenants.read");
            AddIdentity(values, 2, AccountingReaderKey, "finance.item-accounting.read");
            AddIdentity(values, 3, PartSiteReadKey, "Inventory.Items.Read");
            AddIdentity(values, 4, PartSiteAssignKey, "Inventory.Items.Policies.Assign");
            AddIdentity(values, 5, PartSiteEditKey, "Inventory.Items.Policies.Edit");
            AddIdentity(values, 6, DeactivatePartKey, "Inventory.Items.Deactivate");
            AddIdentity(values, 7, ArchivePartKey, "Inventory.Items.Archive");
            AddIdentity(values, 8, EditPartKey, "Inventory.Items.Edit");
            AddIdentity(values, 9, ClonePartKey, "Inventory.Items.Clone");
            AddIdentity(values, 10, CreateBarcodeKey, "Inventory.Items.Barcodes.Create");
            AddIdentity(values, 11, EditBarcodeKey, "Inventory.Items.Barcodes.Edit");
            configuration.AddInMemoryCollection(values);
        });
        builder.ConfigureServices(services =>
        {
            // Minimal-host configuration callbacks can run after Program captures its connection string.
            // Replace only the provider options, leaving the real scoped context/store/publisher/handlers intact.
            services.RemoveAll<DbContextOptions<OberstoneDbContext>>();
            services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<OberstoneDbContext>>();
            services.AddDbContext<OberstoneDbContext>(options => options.UseSqlite(connectionString));
            services.Configure<Anoi.ModuleMessenger.Core.Engines.OutboxRelayOptions>(options => options.PollingIntervalMilliseconds = 100);
            services.Insert(0, ServiceDescriptor.Singleton<IHostedService, TestSchemaInitializer>());
        });
    }
    private static void AddIdentity(Dictionary<string, string?> values, int index, string key, string permission)
    {
        var prefix = $"Authentication:DevelopmentIdentities:{index}:";
        values[prefix + "ApiKey"] = key;
        values[prefix + "TenantId"] = TenantId.ToString();
        values[prefix + "CompanyId"] = CompanyId.ToString();
        values[prefix + "UserId"] = UserId.ToString();
        values[prefix + "Permissions:0"] = permission;
    }
    public override async ValueTask DisposeAsync() { await base.DisposeAsync(); await keeper.DisposeAsync(); }
    private sealed class TestSchemaInitializer(IServiceScopeFactory scopes) : IHostedService
    {
        public async Task StartAsync(CancellationToken ct)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
            if (!db.Database.IsSqlite() || !db.Database.GetConnectionString()!.Contains("Mode=Memory", StringComparison.Ordinal))
                throw new InvalidOperationException("Integration tests must use their own memory database.");
            await db.Database.EnsureCreatedAsync(ct);
        }
        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
