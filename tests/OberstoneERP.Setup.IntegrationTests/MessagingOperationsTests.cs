using System.Net;
using System.IO.Compression;
using System.Text.Json;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class MessagingOperationsTests
{
    private const string ReadKey = "messaging-read-only-test-credential-1234567890";
    private static JsonElement Json(string value) => JsonDocument.Parse(value).RootElement.Clone();
    private static byte[] Encode(byte[] json)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true)) gzip.Write(json);
        return output.ToArray();
    }
    private static OutboxMessage Poison(Guid id, Guid? tenant = null, Guid? company = null, byte[]? payload = null) => new()
    {
        Id = id, EventName = "Test.Messaging.Poison.V1", EventVersion = 1, TypeName = "Test.Messaging.Unknown, Tests",
        Payload = Encode(payload ?? JsonSerializer.SerializeToUtf8Bytes(new { TenantId = tenant ?? TestApplication.TenantId,
            CompanyId = company ?? TestApplication.CompanyId, Secret = "must-never-be-returned" })), 
        CreatedAt = DateTimeOffset.UtcNow, IsDeadLetter = true, RetryCount = 3, LastError = "private exception payload"
    };
    private static Task Seed(TestApplication app, params OutboxMessage[] rows) => Seed(app.Services, rows);
    private static async Task Seed(IServiceProvider services, params OutboxMessage[] rows)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Contains("Mode=Memory", db.Database.GetConnectionString());
        db.Set<OutboxMessage>().AddRange(rows); // Infrastructure-only poison fixture, never business seeding.
        await db.SaveChangesAsync();
        Assert.IsType<Ef10MessagingStorage>(scope.ServiceProvider.GetRequiredService<IOutboxAdminStorage>());
    }

    [Fact]
    public async Task HttpSecurityHidesForeignTenantCompanyAndPayloadAndRejectsUnknownScope()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/setup/messaging/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await HttpJourneyTests.Request(client, HttpMethod.Get,
            "/api/v1/setup/messaging/status", null, apiKey: TestApplication.ReaderKey)).StatusCode);
        var own = Poison(Guid.NewGuid());
        var tenant = Poison(Guid.NewGuid(), tenant: Guid.NewGuid());
        var company = Poison(Guid.NewGuid(), company: Guid.NewGuid());
        var unknown = Poison(Guid.NewGuid(), payload: JsonSerializer.SerializeToUtf8Bytes(new { something = "unscoped" }));
        var lowerCase = Poison(Guid.NewGuid(), payload: JsonSerializer.SerializeToUtf8Bytes(new {
            tenantId = TestApplication.TenantId, companyId = TestApplication.CompanyId }));
        var global = Poison(Guid.NewGuid(), company: Guid.Empty);
        global.EventName = "Erp.Finance.Common.BootstrapReferenceChanged.V1";
        global.Payload = Encode(JsonSerializer.SerializeToUtf8Bytes(new { TenantId = TestApplication.TenantId, CompanyId = Guid.Empty, Kind = "Currency" }));
        var foreignGlobal = Poison(Guid.NewGuid(), tenant: Guid.NewGuid(), company: Guid.Empty);
        foreignGlobal.EventName = global.EventName;
        await Seed(app, own, tenant, company, unknown, lowerCase, global, foreignGlobal);
        using var list = await HttpJourneyTests.Request(client, HttpMethod.Get, "/api/v1/setup/messaging/deadletters", null);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var text = await list.Content.ReadAsStringAsync();
        Assert.DoesNotContain("must-never-be-returned", text);
        Assert.DoesNotContain("private exception", text);
        var ids = Json(text).GetProperty("items").EnumerateArray().Select(x => x.GetProperty("eventId").GetGuid()).ToArray();
        Assert.Contains(own.Id, ids); Assert.Contains(lowerCase.Id, ids); Assert.Contains(global.Id, ids);
        Assert.DoesNotContain(tenant.Id, ids); Assert.DoesNotContain(company.Id, ids); Assert.DoesNotContain(foreignGlobal.Id, ids);
        foreach (var row in new[] { tenant, company, foreignGlobal })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await HttpJourneyTests.Request(client, HttpMethod.Get,
                $"/api/v1/setup/messaging/events/{row.Id}", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await HttpJourneyTests.Request(client, HttpMethod.Post,
                $"/api/v1/setup/messaging/events/{row.Id}/requeue", null, Guid.NewGuid().ToString())).StatusCode);
        }
        Assert.Equal((HttpStatusCode)422, (await HttpJourneyTests.Request(client, HttpMethod.Get,
            $"/api/v1/setup/messaging/events/{unknown.Id}", null)).StatusCode);
        Assert.Equal((HttpStatusCode)422, (await HttpJourneyTests.Request(client, HttpMethod.Post,
            $"/api/v1/setup/messaging/events/{unknown.Id}/requeue", null, "unknown-scope")).StatusCode);
        using var status = await HttpJourneyTests.Request(client, HttpMethod.Get, "/api/v1/setup/messaging/status", null);
        var state = Json(await status.Content.ReadAsStringAsync());
        Assert.Equal(3, state.GetProperty("counts").GetProperty("deadLetter").GetInt32());
        Assert.Equal(JsonValueKind.Null, state.GetProperty("system").ValueKind);
        Assert.Equal("ActorScanWindow", state.GetProperty("countScope").GetString());
    }

    [Fact]
    public async Task RequeueUsesActualStoragePreservesIdentityAndRootReceiptAndDeniesLeasePublishedAndNonDeadLetters()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient();
        var row = Poison(Guid.NewGuid());
        var leased = Poison(Guid.NewGuid()); leased.LeaseOwner = "test-worker"; leased.LeaseExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
        var orphanLease = Poison(Guid.NewGuid()); orphanLease.LeaseExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        var published = Poison(Guid.NewGuid()); published.IsPublished = true;
        var pending = Poison(Guid.NewGuid()); pending.IsDeadLetter = false; pending.LeaseOwner = "test-worker";
        pending.LeaseExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
        await Seed(app, row, leased, orphanLease, published, pending);
        var path = $"/api/v1/setup/messaging/events/{row.Id}/requeue";
        Assert.Equal((HttpStatusCode)428, (await HttpJourneyTests.Request(client, HttpMethod.Post, path, null)).StatusCode);
        foreach (var invalid in new[] { leased, orphanLease, published, pending })
            Assert.Equal(HttpStatusCode.Conflict, (await HttpJourneyTests.Request(client, HttpMethod.Post,
                $"/api/v1/setup/messaging/events/{invalid.Id}/requeue", null, "invalid-" + invalid.Id)).StatusCode);
        using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path, null, "repair-one");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var original = await response.Content.ReadAsStringAsync();
        using var replay = await HttpJourneyTests.Request(client, HttpMethod.Post, path, null, "repair-one");
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replay").Single());
        Assert.Equal(HttpStatusCode.Forbidden, (await HttpJourneyTests.Request(client, HttpMethod.Post, path, null,
            "repair-one", apiKey: TestApplication.ReaderKey)).StatusCode);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var actual = await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == row.Id);
        Assert.Equal(row.Payload, actual.Payload); Assert.Equal(row.EventName, actual.EventName);
        Assert.Equal(row.TypeName, actual.TypeName); Assert.Equal(row.CreatedAt, actual.CreatedAt);
        // The real relay may already have claimed/published/failed the deliberately unknown poison after requeue.
        var audits = await db.Set<MessagingRequeueAudit>().Where(x => x.EventId == row.Id).ToListAsync();
        var audit = Assert.Single(audits);
        Assert.Equal(TestApplication.TenantId, audit.TenantId); Assert.Equal(TestApplication.CompanyId, audit.CompanyId);
        Assert.Equal(TestApplication.UserId, audit.UserId);
        Assert.Equal(Json(original).GetProperty("correlationId").GetString(), audit.TraceId);
        var receipt = Assert.Single(await db.Set<SetupRequestReceipt>().ToListAsync());
        Assert.Contains("setup.messaging.read", receipt.RequiredPermissionsJson);
        Assert.Contains("setup.messaging.requeue", receipt.RequiredPermissionsJson);
        Assert.Equal(original, receipt.ResponseBody);
        Assert.True((await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == leased.Id)).IsDeadLetter);
        Assert.Equal("test-worker", (await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.Id == leased.Id)).LeaseOwner);
    }

    [Fact]
    public async Task ReadCapabilityCannotExposeSystemWatermarksOrReplayRequeue()
    {
        await using var app = new TestApplication();
        using var configured = app.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:DevelopmentIdentities:2:ApiKey"] = ReadKey,
                ["Authentication:DevelopmentIdentities:2:TenantId"] = TestApplication.TenantId.ToString(),
                ["Authentication:DevelopmentIdentities:2:CompanyId"] = TestApplication.CompanyId.ToString(),
                ["Authentication:DevelopmentIdentities:2:UserId"] = TestApplication.UserId.ToString(),
                ["Authentication:DevelopmentIdentities:2:Permissions:0"] = "setup.messaging.read"
            })));
        using var client = configured.CreateClient();
        using var status = await HttpJourneyTests.Request(client, HttpMethod.Get, "/api/v1/setup/messaging/status", null, apiKey: ReadKey);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        var body = Json(await status.Content.ReadAsStringAsync());
        Assert.False(body.GetProperty("capabilities").GetProperty("canRequeue").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await HttpJourneyTests.Request(client, HttpMethod.Get,
            "/api/v1/setup/messaging/status?SystemWide=true", null, apiKey: ReadKey)).StatusCode);
        // Both identities share the actor key, so this is a permission-rechecked receipt replay, not a separate user's receipt.
        var poison = Poison(Guid.NewGuid());
        await Seed(configured.Services, poison);
        var path = $"/api/v1/setup/messaging/events/{poison.Id}/requeue";
        Assert.Equal(HttpStatusCode.OK, (await HttpJourneyTests.Request(client, HttpMethod.Post, path, null, "permission-replay")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await HttpJourneyTests.Request(client, HttpMethod.Post, path, null,
            "permission-replay", apiKey: ReadKey)).StatusCode);
        using var global = await HttpJourneyTests.Request(client, HttpMethod.Get, "/api/v1/setup/messaging/status?SystemWide=true", null);
        Assert.Equal(HttpStatusCode.OK, global.StatusCode);
        Assert.Equal(JsonValueKind.Object, Json(await global.Content.ReadAsStringAsync()).GetProperty("system").ValueKind);
    }

    [Fact]
    public async Task BoundedScanContinuationDoesNotSilentlyMissOwnRowsAfterThousandForeignDeadLetters()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient();
        var foreign = Guid.NewGuid();
        var rows = Enumerable.Range(1, 1000).Select(i => Poison(Guid.Parse($"00000000-0000-0000-0000-{i:000000000000}"), foreign)).ToList();
        var own = Poison(Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"));
        rows.Add(own);
        await Seed(app, rows.ToArray());
        using var first = await HttpJourneyTests.Request(client, HttpMethod.Get, "/api/v1/setup/messaging/deadletters", null);
        var firstBody = Json(await first.Content.ReadAsStringAsync());
        Assert.Empty(firstBody.GetProperty("items").EnumerateArray());
        Assert.True(firstBody.GetProperty("hasMore").GetBoolean());
        var continuation = firstBody.GetProperty("continuation").GetString();
        using var second = await HttpJourneyTests.Request(client, HttpMethod.Get,
            "/api/v1/setup/messaging/deadletters?Continuation=" + Uri.EscapeDataString(continuation!), null);
        var secondBody = Json(await second.Content.ReadAsStringAsync());
        Assert.Equal(own.Id, Assert.Single(secondBody.GetProperty("items").EnumerateArray()).GetProperty("eventId").GetGuid());
        Assert.False(secondBody.GetProperty("hasMore").GetBoolean());
        using var counts = await HttpJourneyTests.Request(client, HttpMethod.Get, "/api/v1/setup/messaging/status", null);
        var countBody = Json(await counts.Content.ReadAsStringAsync());
        Assert.Equal(0, countBody.GetProperty("counts").GetProperty("deadLetter").GetInt32());
        Assert.True(countBody.GetProperty("hasMore").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await HttpJourneyTests.Request(client, HttpMethod.Get,
            "/api/v1/setup/messaging/status?Continuation=" + Uri.EscapeDataString(continuation!), null)).StatusCode);
    }
}
