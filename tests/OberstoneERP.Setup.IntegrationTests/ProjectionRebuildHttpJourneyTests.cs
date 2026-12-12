extern alias erp;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Xunit;
using ErpProgram = erp::Program;

namespace OberstoneERP.Tests;

/// <summary>Real HTTP and claimed ROOT pipeline on test-owned SQLite; no synthetic participants or preparation/progress injection.</summary>
public sealed class ProjectionRebuildHttpJourneyTests
{
    private const string Route = "/api/v1/setup/messaging/rebuilds";
    private const string ForeignKey = "rebuild-foreign-admin-test-only-12345678901234567890";
    private const string MessagingReaderKey = "rebuild-messaging-read-only-test-12345678901234567890";

    private sealed class BridgeFailures { public Exception? Last; }
    private sealed class CapturingBridge(IServiceScopeFactory scopes, BridgeFailures failures) : IProjectionRebuildBridge
    {
        private readonly ProjectionRebuildBridgeCoordinator actual = new(scopes);
        public async Task<ProjectionRebuildBridgeStepResult> TakeBoundedStepAsync(Guid operationId, Guid workerId, long currentClaim, CancellationToken ct = default)
        {
            try { return await actual.TakeBoundedStepAsync(operationId, workerId, currentClaim, ct); }
            catch (Exception error) { failures.Last = error; throw; }
        }
    }

    private sealed class Journey : IAsyncDisposable
    {
        private readonly TestApplication application = new();
        private readonly BridgeFailures failures = new();
        public void AssertNoBridgeFailure()
        {
            if (failures.Last is { } error) throw new InvalidOperationException("Actual ROOT bridge failed (test-memory diagnostics only).", error);
        }
        public WebApplicationFactory<ErpProgram> Host { get; }
        public HttpClient Client { get; }
        public Journey()
        {
            Host = application.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:DevelopmentIdentities:3:ApiKey"] = ForeignKey,
                    ["Authentication:DevelopmentIdentities:3:TenantId"] = "99999999-9999-9999-9999-999999999999",
                    ["Authentication:DevelopmentIdentities:3:CompanyId"] = "88888888-8888-8888-8888-888888888888",
                    ["Authentication:DevelopmentIdentities:3:UserId"] = "77777777-7777-7777-7777-777777777777",
                    ["Authentication:DevelopmentIdentities:3:Permissions:0"] = "*",
                    ["Authentication:DevelopmentIdentities:4:ApiKey"] = MessagingReaderKey,
                    ["Authentication:DevelopmentIdentities:4:TenantId"] = TestApplication.TenantId.ToString(),
                    ["Authentication:DevelopmentIdentities:4:CompanyId"] = TestApplication.CompanyId.ToString(),
                    ["Authentication:DevelopmentIdentities:4:UserId"] = TestApplication.UserId.ToString(),
                    ["Authentication:DevelopmentIdentities:4:Permissions:0"] = "setup.messaging.read"
                }));
                builder.ConfigureServices(services =>
                {
                    // Only scheduling is made deterministic. Actual package relay, storage, handlers,
                    // owner exporters, canonical recipes and all claimed effect guards remain real.
                    foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService) &&
                                 x.ImplementationType == typeof(ProjectionRebuildWorker)).ToArray()) services.Remove(descriptor);
                    // Transparent diagnostics only: all arguments and real coordinator behavior are retained.
                    // Exceptions are rethrown and never persisted or exposed by production HTTP status.
                    services.RemoveAll<IProjectionRebuildBridge>();
                    services.AddSingleton<IProjectionRebuildBridge>(sp => new CapturingBridge(sp.GetRequiredService<IServiceScopeFactory>(), failures));
                });
            });
            Client = Host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        }
        public Task<HttpResponseMessage> Request(HttpMethod method, string path, object? body = null,
            string? key = null, string? etag = null, string? actor = null) =>
            HttpJourneyTests.Request(Client, method, path, body, key, etag, actor);
        public async Task<ProjectionRebuildStatus> Status(Guid id)
        {
            using var response = await Request(HttpMethod.Get, $"{Route}/{id}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var status = await response.Content.ReadFromJsonAsync<ProjectionRebuildStatus>();
            Assert.NotNull(status);
            Assert.Equal($"\"{status.Version}\"", response.Headers.ETag?.Tag);
            return status;
        }
        public async Task<ProjectionRebuildStatus> Finish(Guid id)
        {
            var executor = Host.Services.GetRequiredService<ProjectionRebuildExecutor>();
            for (var step = 0; step < 512; step++)
            {
                var status = await Status(id);
                AssertNoBridgeFailure();
                if (status.State == "Succeeded") return status;
                Assert.DoesNotContain(status.State, new[] { "Failed", "Cancelled", "WaitingOwners" });
                Assert.True(await executor.ExecuteOneAsync(id, default), $"No claimed step at bounded attempt {step}; state {status.State}, phase {status.Bridge?.Phase}, error {status.SafeErrorCode}.");
            }
            var final = await Status(id);
            Assert.Fail($"Real rebuild exceeded 512 bounded actions: {final.State}/{final.Bridge?.Phase}/{final.SafeErrorCode}.");
            return final;
        }
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Host.DisposeAsync();
            await application.DisposeAsync();
        }
    }

    [Fact]
    public async Task NonemptyHttpMastersRebuildThroughTwelveRealOwnersAndReleaseAtomically()
    {
        await using var journey = new Journey();
        using var tenant = await journey.Request(HttpMethod.Post, "/api/v1/tenants",
            new { code = "REBUILD", name = "Rebuild tenant", timeZoneId = "UTC", locale = "en-US" }, "rebuild-tenant");
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        using var currency = await journey.Request(HttpMethod.Post, "/api/v1/currencies",
            new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 }, "rebuild-currency");
        Assert.Equal(HttpStatusCode.Created, currency.StatusCode);
        var currencyBody = await currency.Content.ReadFromJsonAsync<JsonElement>();
        var currencyId = currencyBody.GetProperty("id").GetGuid();
        using var company = await journey.Request(HttpMethod.Post, "/api/v1/companies",
            new { code = "REBUILDCO", name = "Rebuild company", defaultCurrencyId = currencyId }, "rebuild-company");
        Assert.Equal(HttpStatusCode.Created, company.StatusCode);

        using var created = await journey.Request(HttpMethod.Post, Route, new { target = "TenantGlobalCatalog" }, "rebuild-real-nonempty");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var original = await created.Content.ReadAsStringAsync();
        var operation = JsonSerializer.Deserialize<ProjectionRebuildStatus>(original, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        using var replay = await journey.Request(HttpMethod.Post, Route, new { target = "TenantGlobalCatalog" }, "rebuild-real-nonempty");
        Assert.Equal(created.StatusCode, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        Assert.Equal(created.Headers.ETag, replay.Headers.ETag);
        Assert.Equal(created.Headers.Location, replay.Headers.Location);
        using var deniedReplay = await journey.Request(HttpMethod.Post, Route, new { target = "TenantGlobalCatalog" }, "rebuild-real-nonempty", actor: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, deniedReplay.StatusCode);
        using var conflictingBody = await journey.Request(HttpMethod.Post, Route, new { target = "DifferentTarget" }, "rebuild-real-nonempty");
        Assert.Equal(HttpStatusCode.Conflict, conflictingBody.StatusCode);
        using var overlap = await journey.Request(HttpMethod.Post, Route, new { target = "TenantGlobalCatalog" }, "rebuild-overlap");
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);

        var status = await journey.Finish(operation.Id);
        Assert.NotNull(status.Bridge);
        Assert.Equal("Completed", status.Bridge.Phase);
        Assert.True(status.Bridge.Published);
        Assert.Equal(12, status.Bridge.OwnerWork.Count);
        Assert.All(status.Bridge.OwnerWork, owner => Assert.True(owner.Prepared));
        Assert.All(status.Bridge.OwnerWork.Where(x => !x.SourceOnly), owner => Assert.True(owner.FinalVerified));
        Assert.NotNull(status.Bridge.InitialHead);
        Assert.NotNull(status.Bridge.PreparedHead);
        Assert.NotNull(status.Bridge.FinalHead);
        Assert.True(status.Bridge.FinalHead >= status.Bridge.PreparedHead);
        Assert.True(RebuildProofs.IsDigest(status.Bridge.FinalBarrierDigest));

        await using var scope = journey.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Contains("Mode=Memory", db.Database.GetConnectionString());
        var pointer = await db.Set<RootTenantProjectionVisibility>().AsNoTracking().SingleAsync(x => x.TenantId == TestApplication.TenantId);
        Assert.Equal(operation.Generation, pointer.GenerationId);
        var gates = await db.Set<ProjectionModuleEpoch>().AsNoTracking().Where(x => x.TenantId == TestApplication.TenantId).ToListAsync();
        Assert.Equal(12, gates.Count);
        Assert.All(gates, gate => { Assert.False(gate.Fenced); Assert.Equal(Guid.Empty, gate.OperationId); Assert.Equal(Guid.Empty, gate.GateToken); });
        Assert.Null((await db.Set<ProjectionRebuildTenantGate>().AsNoTracking().SingleAsync(x => x.TenantId == TestApplication.TenantId)).ActiveOperationId);
        var barrier = await db.Set<ProjectionRebuildFinalBarrierEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operation.Id);
        Assert.Equal(status.Bridge.FinalBarrierDigest, barrier.ProofDigest);
        Assert.Equal(status.Bridge.FinalHead, barrier.FinalHead);
        var owners = JsonSerializer.Deserialize<ProjectionRebuildOwnerFinalEvidence[]>(barrier.OwnersJson)!;
        Assert.Equal(11, owners.Length);
        Assert.Equal(11, owners.Select(x => x.Owner).Distinct().Count());
        Assert.All(owners, owner => { Assert.Equal(barrier.FinalHead, owner.AppliedThrough); Assert.True(RebuildProofs.IsDigest(owner.CanonicalDigest)); Assert.True(RebuildProofs.IsDigest(owner.ProgressDigest)); Assert.NotEqual(Guid.Empty, owner.DatasetId); });
        var finance = await db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleAsync(x => x.OperationId == operation.Id && x.Phase == SourceOnlyPublicationPhase.Final);
        Assert.True(finance.SourceFactCount > 0);
        Assert.Equal(0, finance.ExpectedProjectionRows);
        Assert.Equal(0, finance.ActualProjectionRows);
        Assert.Equal(barrier.FinalHead, finance.CoveredThrough);
        Assert.Equal(finance.ProofDigest, barrier.SourceOnlyFinalDigest);
        using var savedCurrency = await journey.Request(HttpMethod.Get, $"/api/v1/currencies/{currencyId}");
        Assert.Equal(HttpStatusCode.OK, savedCurrency.StatusCode);
        Assert.Equal(currency.Headers.ETag, savedCurrency.Headers.ETag);
    }

    [Fact]
    public async Task SystemDeliveryHealthIsAdminOnlyClosedAndMatchesNativeDurableOffsets()
    {
        // No publishers or rebuilds are seeded: the actual hosted native driver observes a stable empty log.
        await using var journey = new Journey();
        const string scopedRoute = "/api/v1/setup/messaging/status";
        const string systemRoute = scopedRoute + "?SystemWide=true";
        using var unauthenticated = await journey.Client.GetAsync(systemRoute);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using var denied = await journey.Request(HttpMethod.Get, systemRoute, actor: MessagingReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var scoped = await journey.Request(HttpMethod.Get, scopedRoute, actor: MessagingReaderKey);
        Assert.Equal(HttpStatusCode.OK, scoped.StatusCode);
        var scopedBody = await scoped.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, scopedBody.GetProperty("system").ValueKind);
        using var admin = await journey.Request(HttpMethod.Get, systemRoute);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        var text = await admin.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(text).RootElement;
        var system = body.GetProperty("system");
        var delivery = system.GetProperty("delivery").EnumerateArray().ToArray();
        var names = SetupComposition.Owners.Where(x => x != "Finance.Common").OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(11, delivery.Length);
        Assert.Equal(names, delivery.Select(x => x.GetProperty("consumer").GetString()!).OrderBy(x => x, StringComparer.Ordinal));
        await using var scope = journey.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Contains("Mode=Memory", db.Database.GetConnectionString());
        var head = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1).Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync() ?? 0;
        Assert.Equal(0, head);
        Assert.Equal(head, system.GetProperty("eventLogHead").GetInt64());
        var offsets = await db.Set<ConsumerOffset>().AsNoTracking().ToDictionaryAsync(x => x.ConsumerName, x => x.LastProcessedSequenceNumber);
        foreach (var item in delivery)
        {
            var name = item.GetProperty("consumer").GetString()!;
            Assert.Equal(offsets.GetValueOrDefault(name), item.GetProperty("appliedThrough").GetInt64());
            Assert.Equal(head, item.GetProperty("durableHead").GetInt64());
            var state = item.GetProperty("state");
            if (state.ValueKind == JsonValueKind.String) Assert.Contains(state.GetString(), new[] { "Waiting", "Fenced", "Current", "Retrying" });
            else Assert.InRange(state.GetInt32(), 0, 3);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("safeErrorCode").ValueKind);
            Assert.False(item.TryGetProperty("tenantId", out _));
            Assert.False(item.TryGetProperty("companyId", out _));
            Assert.False(item.TryGetProperty("payload", out _));
            Assert.False(item.TryGetProperty("exception", out _));
        }
        Assert.DoesNotContain(TestApplication.TenantId.ToString(), text);
        Assert.DoesNotContain(TestApplication.CompanyId.ToString(), text);
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("StackTrace", text);
        Assert.False(body.GetProperty("capabilities").GetProperty("rawPayloadAvailable").GetBoolean());
    }

    [Fact]
    public async Task HttpScopePermissionsIdempotencyAndStrongControlEtagsRemainEnforced()
    {
        await using var journey = new Journey();
        using var unauthenticated = await journey.Client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using var reader = await journey.Request(HttpMethod.Get, Route, actor: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, reader.StatusCode);
        using var missingKey = await journey.Request(HttpMethod.Post, Route, new { target = "TenantGlobalCatalog" });
        Assert.Equal((HttpStatusCode)428, missingKey.StatusCode);
        using var created = await journey.Request(HttpMethod.Post, Route, new { target = "TenantGlobalCatalog" }, "rebuild-security-create");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var operation = (await created.Content.ReadFromJsonAsync<ProjectionRebuildStatus>())!;
        var cancel = $"{Route}/{operation.Id}/cancel";
        using var foreign = await journey.Request(HttpMethod.Get, $"{Route}/{operation.Id}", actor: ForeignKey);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var foreignList = await journey.Request(HttpMethod.Get, Route, actor: ForeignKey);
        Assert.Equal(HttpStatusCode.OK, foreignList.StatusCode);
        var list = await foreignList.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(list.GetProperty("items").EnumerateArray());
        using var foreignCancel = await journey.Request(HttpMethod.Post, cancel, key: "foreign-rebuild-cancel", etag: created.Headers.ETag?.Tag, actor: ForeignKey);
        Assert.Equal(HttpStatusCode.NotFound, foreignCancel.StatusCode);
        using var missingEtag = await journey.Request(HttpMethod.Post, cancel, key: "cancel-no-etag");
        Assert.Equal((HttpStatusCode)428, missingEtag.StatusCode);
        using var weak = await journey.Request(HttpMethod.Post, cancel, key: "cancel-weak-etag", etag: "W/\"1\"");
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        using var stale = await journey.Request(HttpMethod.Post, cancel, key: "cancel-stale-etag", etag: "\"9223372036854775807\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        var before = await journey.Status(operation.Id);
        using var cancelled = await journey.Request(HttpMethod.Post, cancel, key: "cancel-current-etag", etag: $"\"{before.Version}\"");
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var body = await cancelled.Content.ReadFromJsonAsync<ProjectionRebuildStatus>();
        Assert.True(body!.CancellationRequested);
        Assert.True(body.Version > before.Version);
        Assert.Equal($"\"{body.Version}\"", cancelled.Headers.ETag?.Tag);
        Assert.True(await journey.Host.Services.GetRequiredService<ProjectionRebuildExecutor>().ExecuteOneAsync(operation.Id, default));
        await using (var diagnosticScope = journey.Host.Services.CreateAsyncScope())
        {
            var diagnosticDb = diagnosticScope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
            Console.WriteLine($"Cancellation diagnostic: bridges={await diagnosticDb.Set<ProjectionRebuildBridgeState>().CountAsync(x => x.OperationId == operation.Id)}; pointers={await diagnosticDb.Set<RootTenantProjectionVisibility>().CountAsync(x => x.TenantId == TestApplication.TenantId)}; gates={await diagnosticDb.Set<ProjectionModuleEpoch>().CountAsync(x => x.TenantId == TestApplication.TenantId)}; state={(await journey.Status(operation.Id)).State}");
        }
        journey.AssertNoBridgeFailure();
        Assert.Equal("Cancelled", (await journey.Status(operation.Id)).State);
    }
}
