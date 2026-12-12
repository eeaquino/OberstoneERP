using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Real HTTP authoring, authenticated approval, outbox delivery and concrete owner
/// mutations only. No store access, event injection, fake confirmations or finance activation.</summary>
public sealed class EngineeringChangeJourneyTests
{
    private const string Changes = "/api/v1/engineering-change-orders";

    [Fact]
    public async Task ApprovedEcoReleasesActualBomAndRoutingForApprovedDraftManufacturedPart()
    {
        await using var app = new TestApplication();
        using var client = Client(app);
        var h = new Journey(client);
        var b = await Blueprint(h);
        var commands = Commands(b, EngineeringChangeActionV2.Release);
        await ContractAndRejections(h, client, commands);
        await Execute(h, b, commands, "RELEASE", "Active");
        Assert.Equal("Draft", P((await h.Get(b.PartPath)).Json, "setupStatus").GetString());
        Assert.Equal("Approved", P((await h.Get(b.RevisionPath)).Json, "status").GetString());
        var bom = await h.Get(b.BomPath);
        var routing = await h.Get(b.RoutingPath);
        Assert.Equal(2m, P(P(P(bom.Json, "definition"), "components")[0], "quantity").GetDecimal());
        Assert.Equal(0.1m, P(P(P(routing.Json, "operations")[0], "values"), "runTimePerUnitHours").GetDecimal());
        await h.Send(HttpMethod.Post, b.BomPath + "/components", new { partId = Guid.NewGuid(), uomId = b.UnitId, quantity = 99m, lineNumber = 20 }, HttpStatusCode.Conflict, bom.Tag);
        await h.Send(HttpMethod.Post, b.RoutingPath + "/operations", new { operationSequence = 20, code = "TAMPER", name = "Tamper", workCenterId = Guid.NewGuid() }, HttpStatusCode.Conflict, routing.Tag);
    }

    [Fact]
    public async Task ApprovedEcoArchivesActualReleasedDefinitionsWithoutRewritingExecutableHistory()
    {
        await using var app = new TestApplication();
        using var client = Client(app);
        var h = new Journey(client);
        var b = await Blueprint(h);
        var bomRelease = await h.Action(b.BomPath, "release", HttpStatusCode.Accepted);
        await h.Operation(P(bomRelease.Json, "statusUrl").GetString()!);
        await h.Action(b.RoutingPath, "release");
        b = b with { Bom = await h.Get(b.BomPath), Routing = await h.Get(b.RoutingPath) };
        Assert.Equal("Active", P(b.Bom.Json, "status").GetString());
        Assert.Equal("Active", P(b.Routing.Json, "status").GetString());
        // BOM detail serves the frozen release snapshot, not reconstructed draft children.
        // Routing has no snapshot GET: preserve every executable operation and header value,
        // and independently read its owner versions endpoint for the archived active flag.
        var bomSnapshot = P(b.Bom.Json, "definition").GetRawText();
        var routingOperations = P(b.Routing.Json, "operations").GetRawText();
        var routingValues = P(b.Routing.Json, "values").GetRawText();
        await Execute(h, b, Commands(b, EngineeringChangeActionV2.Archive), "ARCHIVE", "Archived");
        var bom = await h.Get(b.BomPath);
        var routing = await h.Get(b.RoutingPath);
        Assert.False(P(bom.Json, "isActive").GetBoolean());
        Assert.Equal(bomSnapshot, P(bom.Json, "definition").GetRawText());
        Assert.Equal(routingOperations, P(routing.Json, "operations").GetRawText());
        Assert.Equal(routingValues, P(routing.Json, "values").GetRawText());
        var versions = await h.Get(b.RoutingPath + "/versions");
        var archived = P(versions.Json, "versions").EnumerateArray().Single(x => P(x, "id").GetGuid() == Id(routing));
        Assert.Equal("Archived", P(archived, "status").GetString());
        Assert.False(P(archived, "isActive").GetBoolean());
        foreach (var target in new[] { (Kind: "Bom", Row: bom), (Kind: "Routing", Row: routing) })
            await h.Poll(Changes + $"/change-targets/by-ids?kind={target.Kind}&ids={Id(target.Row)}", x =>
                P(x, "items").EnumerateArray().Any(i => P(i, "id").GetGuid() == Id(target.Row) &&
                    P(i, "sourceVersion").GetInt64() == Version(target.Row) && !P(i, "isActive").GetBoolean() && !P(i, "isSelectable").GetBoolean()));
    }

    private static ChangeCommandV2[] Commands(BlueprintResult b, EngineeringChangeActionV2 action) =>
    [
        new(Guid.NewGuid(), "Manufacturing.BillOfMaterials", "Bom", Id(b.Bom), Version(b.Bom), action, action == EngineeringChangeActionV2.Archive ? "Approved retirement of released BOM" : null),
        new(Guid.NewGuid(), "Manufacturing.Routing", "Routing", Id(b.Routing), Version(b.Routing), action, action == EngineeringChangeActionV2.Archive ? "Approved retirement of released routing" : null)
    ];

    private static async Task ContractAndRejections(Journey h, HttpClient client, ChangeCommandV2[] commands)
    {
        var metadata = await h.Get(Changes + "/metadata");
        Assert.Equal(2, P(metadata.Json, "protocolVersion").GetInt32());
        Assert.False(P(metadata.Json, "genericPatchSupported").GetBoolean());
        Assert.Contains(P(metadata.Json, "authoringFields").EnumerateArray(), x => x.GetString() == "Commands[].LineId");
        Assert.Contains(P(metadata.Json, "serverCapturedFields").EnumerateArray(), x => x.GetString() == "CapturedPermissions");
        var permissions = await h.Send(HttpMethod.Post, Changes + "/required-permissions", new { commands }, HttpStatusCode.OK);
        Assert.Equal(new[] { "Manufacturing.BillOfMaterials.Release", "manufacturing.routing.release" }, P(permissions.Json, "requiredPermissions").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Empty(P(permissions.Json, "missingPermissions").EnumerateArray());
        await h.Send(HttpMethod.Post, Changes, new { code = "WRONGOWNER", title = "Invalid owner", commands = new[] { commands[0] with { Owner = "Inventory.Items" } } }, HttpStatusCode.UnprocessableEntity);
        await h.Send(HttpMethod.Post, Changes, new { code = "WRONGACTION", title = "Invalid closed action", commands = new[] { commands[0] with { Action = (EngineeringChangeActionV2)999 } } }, HttpStatusCode.UnprocessableEntity);
        using var denied = await HttpJourneyTests.Request(client, HttpMethod.Post, Changes, new { code = "DENIED", title = "No authority", commands }, Guid.NewGuid().ToString("N"), apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    private static async Task Execute(Journey h, BlueprintResult b, ChangeCommandV2[] commands, string code, string targetStatus)
    {
        foreach (var c in commands)
            await h.Poll(Changes + $"/change-targets/by-ids?kind={c.Kind}&ids={c.TargetId}", x => P(x, "items").EnumerateArray().Any(i =>
                P(i, "id").GetGuid() == c.TargetId && P(i, "sourceVersion").GetInt64() == c.ExpectedVersion && P(i, "isSelectable").GetBoolean()));
        var change = await h.Create(Changes, new { code, title = "Approved concrete owner actions", commands });
        var path = Changes + $"/{Id(change)}";
        await h.Action(path, "implement", HttpStatusCode.Conflict);
        await h.Action(path, "submit");
        change = await h.Action(path, "approve");
        Assert.Equal("Approved", P(change.Json, "status").GetString());
        Assert.Equal(TestApplication.UserId, P(change.Json, "approvedBy").GetGuid());
        Assert.NotEqual(JsonValueKind.Null, P(change.Json, "approvedAt").ValueKind);
        Assert.Equal(Version(change), P(change.Json, "approvedVersion").GetInt64());
        Assert.False(string.IsNullOrWhiteSpace(P(change.Json, "approvedPayloadDigest").GetString()));
        Assert.Equal(commands.Select(c => c.LineId), P(change.Json, "commands").EnumerateArray().Select(c => P(c, "lineId").GetGuid()));
        // Approval is not implementation: the actual owner versions must still be original.
        Assert.Equal(commands[0].ExpectedVersion, Version(await h.Get(b.BomPath)));
        Assert.Equal(commands[1].ExpectedVersion, Version(await h.Get(b.RoutingPath)));
        await h.Send(HttpMethod.Put, path, new { code, title = "Tampered approval", commands = new[] { commands[0] with { ExpectedVersion = commands[0].ExpectedVersion + 1 } } }, HttpStatusCode.Conflict, change.Tag);
        var key = Guid.NewGuid().ToString("N");
        var accepted = await h.Send(HttpMethod.Post, path + "/implement", new { }, HttpStatusCode.Accepted, change.Tag, key);
        var operationPath = $"/api/v1/manufacturing-engineering/operations/{Id(accepted)}";
        Assert.Equal(operationPath, accepted.Location);
        Assert.Equal("WaitingForReferences", P(accepted.Json, "status").GetString());
        Assert.Equal(Id(change), P(accepted.Json, "targetId").GetGuid());
        Assert.NotEqual(Guid.Empty, P(accepted.Json, "correlationId").GetGuid());
        var operation = await h.Operation(operationPath);
        var evidence = P(operation.Json, "evidence").EnumerateArray().ToArray();
        Assert.Equal(commands.Length, evidence.Length);
        foreach (var c in commands)
            Assert.Contains(evidence, x => P(x, "kind").GetString() == c.Kind && P(x, "id").GetGuid() == c.TargetId &&
                P(x, "expectedVersion").GetInt64() == c.ExpectedVersion && P(x, "observedVersion").GetInt64() > c.ExpectedVersion);
        Assert.Empty(P(operation.Json, "issues").EnumerateArray());
        Assert.Equal("Implemented", P((await h.Get(path)).Json, "status").GetString());
        var bom = await h.Get(b.BomPath);
        var routing = await h.Get(b.RoutingPath);
        Assert.Equal(targetStatus, P(bom.Json, "status").GetString());
        Assert.Equal(targetStatus, P(routing.Json, "status").GetString());
        Assert.True(Version(bom) > commands[0].ExpectedVersion);
        Assert.True(Version(routing) > commands[1].ExpectedVersion);
        var replay = await h.Send(HttpMethod.Post, path + "/implement", new { }, HttpStatusCode.Accepted, change.Tag, key);
        Assert.Equal(accepted.Json.GetRawText(), replay.Json.GetRawText());
        // Fresh HTTP keys do not reopen a completed operation or execute its lines twice.
        await h.Action(path, "retry", HttpStatusCode.Conflict);
        Assert.Equal(Version(bom), Version(await h.Get(b.BomPath)));
        Assert.Equal(Version(routing), Version(await h.Get(b.RoutingPath)));
        Assert.Equal(P(operation.Json, "correlationId").GetGuid(), P((await h.Get(operationPath)).Json, "correlationId").GetGuid());
    }

    // Minimal real source bootstrap, derived from ManufacturedPartJourneyTests: all children
    // precede revision approval; no production activation, calendars or direct database seeding.
    private static async Task<BlueprintResult> Blueprint(Journey h)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenant = await h.Create("/api/v1/tenants", new { code = "ECO", name = "Engineering tenant", timeZoneId = "UTC", locale = "en-US" });
        Assert.Equal(TestApplication.TenantId, Id(tenant));
        var currency = await h.Create("/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 });
        var company = await h.Create("/api/v1/companies", new { code = "ECOCO", name = "Engineering company", defaultCurrencyId = Id(currency) });
        Assert.Equal(TestApplication.CompanyId, Id(company));
        var site = await h.Create("/api/v1/sites", new { code = "FACTORY", name = "Factory", timeZoneId = "UTC" });
        var unit = await h.Create("/api/v1/uoms", new { code = "EA", name = "Each", uomClass = 0, decimalPlaces = 0 });
        var group = await h.Create("/api/v1/inventory/item-groups", new { code = "MFG", name = "Manufacturing" });
        var part = await h.Create("/api/v1/inventory/parts", new { partNumber = "ASSEMBLY", name = "Assembly", itemGroupId = Id(group), baseUomId = Id(unit), productionUomId = Id(unit), itemType = "Manufactured", productType = "Stock", revisionControl = "RevisionOptional" });
        var material = await h.Create("/api/v1/inventory/parts", new { partNumber = "MATERIAL", name = "Material", itemGroupId = Id(group), baseUomId = Id(unit) });
        var partPath = $"/api/v1/inventory/parts/{Id(part)}";
        var revision = await h.Create(partPath + "/revisions", new { revisionCode = "A", specification = "Approved ECO specification", effectiveFrom = date, isDefault = true }, part.Tag);
        var revisionPath = partPath + $"/revisions/{Id(revision)}";
        await h.Action(revisionPath, "submit");
        revision = await h.Action(revisionPath, "approve");
        Assert.Equal("Approved", P(revision.Json, "status").GetString());
        Assert.Equal("Draft", P((await h.Get(partPath)).Json, "setupStatus").GetString());
        var bom = await h.Create("/api/v1/manufacturing/boms", new { code = "ASSEMBLY-BOM", name = "Assembly BOM", versionLabel = "A", partId = Id(part), partRevisionId = Id(revision), siteId = Id(site), baseUomId = Id(unit), baseQuantity = 1m, yieldPercentage = 1m, effectiveFrom = date, isPrimary = true });
        var bomPath = $"/api/v1/manufacturing/boms/{Id(bom)}";
        bom = await h.Create(bomPath + "/components", new { partId = Id(material), uomId = Id(unit), quantity = 2m, lineNumber = 10, revisionPolicy = "None", comment = "Real owner-authored component" }, bom.Tag);
        var resourceGroupBody = new { code = "ASSEMBLY", name = "Assembly resources", siteId = Id(site), uomId = Id(unit), resourceGroup = new { allowsParallelScheduling = true } };
        await h.Ready("/api/v1/resource-groups/validate", resourceGroupBody);
        var resources = await h.Create("/api/v1/resource-groups", resourceGroupBody);
        var workCenter = await h.Create("/api/v1/work-centers", new { code = "BENCH", name = "Bench", siteId = Id(site), workCenter = new { primaryResourceGroupId = Id(resources) } });
        var resource = await h.Create("/api/v1/resources", new { code = "OPERATOR", name = "Operator", siteId = Id(site), uomId = Id(unit), resource = new { resourceType = 1, primaryResourceGroupId = Id(resources), dailyCapacity = 8, efficiencyFactor = 1m, concurrentOperations = 1 } });
        var routing = await h.Create("/api/v1/manufacturing/routings", new { code = "ASSEMBLY-ROUTE", name = "Assembly routing", partId = Id(part), revisionId = Id(revision), siteId = Id(site), routingVersion = "A", effectiveFrom = date, minimumLotSize = 0m, maximumLotSize = 100m, isPrimary = true });
        var routingPath = $"/api/v1/manufacturing/routings/{Id(routing)}";
        routing = await h.Create(routingPath + "/operations", new { operationSequence = 10, code = "ASSEMBLE", name = "Assemble", workCenterId = Id(workCenter), defaultResourceId = Id(resource), setupTimeHours = 0.25m, runTimePerUnitHours = 0.1m, minimumCrewSize = 1, minimumTransferQuantity = 1m }, routing.Tag);
        await h.Ready(bomPath + "/validate");
        await h.Ready(routingPath + "/validate");
        return new(partPath, revisionPath, bomPath, routingPath, await h.Get(bomPath), await h.Get(routingPath), Id(unit));
    }

    private static HttpClient Client(TestApplication app) => app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    private static Guid Id(Response r) => P(r.Json, "id").GetGuid();
    private static long Version(Response r) => P(r.Json, "version").GetInt64();
    private static JsonElement P(JsonElement json, string name) => json.EnumerateObject().Single(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    private sealed record Response(JsonElement Json, string? Tag, string? Location);
    private sealed record BlueprintResult(string PartPath, string RevisionPath, string BomPath, string RoutingPath, Response Bom, Response Routing, Guid UnitId);

    private sealed class Journey(HttpClient client)
    {
        internal Task<Response> Get(string path) => Send(HttpMethod.Get, path, null, HttpStatusCode.OK);
        internal Task<Response> Create(string path, object body, string? tag = null) => Send(HttpMethod.Post, path, body, HttpStatusCode.Created, tag);
        internal async Task<Response> Action(string path, string action, HttpStatusCode expected = HttpStatusCode.OK)
        {
            var row = await Get(path);
            Assert.NotNull(row.Tag);
            return await Send(HttpMethod.Post, path + "/" + action, new { }, expected, row.Tag);
        }
        internal async Task<Response> Send(HttpMethod verb, string path, object? body, HttpStatusCode expected, string? tag = null, string? key = null)
        {
            using var response = await HttpJourneyTests.Request(client, verb, path, body, verb == HttpMethod.Get ? null : key ?? Guid.NewGuid().ToString("N"), tag);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{verb} {path}: expected {(int)expected}, actual {(int)response.StatusCode}; {text}");
            return new(JsonDocument.Parse(text).RootElement.Clone(), response.Headers.ETag?.Tag, response.Headers.Location?.ToString());
        }
        internal async Task<Response> Poll(string path, Func<JsonElement, bool> predicate, object? body = null)
        {
            var clock = Stopwatch.StartNew();
            Response last;
            do
            {
                last = body == null ? await Get(path) : await Send(HttpMethod.Post, path, body, HttpStatusCode.OK);
                if (predicate(last.Json)) return last;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100); // Backoff only after observing an unready owner/projection.
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"HTTP owner/projection did not become ready: {path}; {last.Json.GetRawText()}");
            return last;
        }
        internal Task<Response> Ready(string path, object? body = null) => Poll(path, x => P(x, "isReady").GetBoolean(), body ?? new { });
        internal async Task<Response> Operation(string path)
        {
            var row = await Poll(path, x => P(x, "status").GetString() is "Succeeded" or "Rejected" or "Failed" or "TimedOut");
            Assert.True(P(row.Json, "status").GetString() == "Succeeded", $"Actual owner execution failed: {row.Json.GetRawText()}");
            return row;
        }
    }
}
