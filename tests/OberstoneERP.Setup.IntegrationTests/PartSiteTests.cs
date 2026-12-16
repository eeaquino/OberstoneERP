using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using Xunit;
using static OberstoneERP.Tests.HttpJourneyTests;
using static OberstoneERP.Tests.TestApplication;

namespace OberstoneERP.Tests;

public sealed class PartSiteTests
{
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public void ConcreteHandlersOwnAllSixRoutesWithoutPolicyDispatch()
    {
        var service = typeof(PartSetupService);
        foreach (var name in new[] { "Queries.SearchPartSites", "Queries.GetPartSite", "Queries.GetPartSiteOptions",
                     "Queries.HydratePartSites", "Commands.CreatePartSite", "Commands.UpdatePartSite" })
        {
            var handler = service.Assembly.GetType($"{service.Namespace}.{name}Handler");
            Assert.True(handler != null && !handler.IsAbstract && typeof(FastEndpoints.IEndpoint).IsAssignableFrom(handler), name);
        }
        Assert.DoesNotContain(service.GetMethods(), m => m.Name is "PolicySave" or "PolicyList" or "PolicyGet" or "PolicyOptions" or "HydratePolicies");
    }

    [Fact]
    public async Task OpenApiPreservesSiteAndWarehouseOperations()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var paths = (await Get<JsonElement>(client, "/openapi/v1.json")).GetProperty("paths");
        foreach (var resource in new[] { "sites", "warehouses" })
        {
            var root = "/api/v1/inventory/parts/{partId}/" + resource;
            var operations = paths.EnumerateObject().Where(x => x.Name.StartsWith(root, StringComparison.Ordinal))
                .SelectMany(path => path.Value.EnumerateObject().Where(x => x.Name is "get" or "post" or "put" or "delete" or "patch")
                    .Select(operation => operation.Name + path.Name[root.Length..]));
            string[] expected = ["get", "get/{id}", "get/hydrate", "get/options", "post", "put/{id}"];
            Assert.Equal(expected.Order(), operations.Order());
        }
    }

    [Fact]
    public async Task OwnerOptionsFilterByParentAndHydrationUsesPostWithRawArrays()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var j = new PurchasedPartJourneyTests.Journey(client);
        async Task<Guid> Create(string resource, object body) =>
            (await j.Post("/api/v1/" + resource, body, resource, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await Create("tenants", new { code = "TEST", name = "Test", timeZoneId = "UTC", locale = "en-US" });
        var currency = await Create("currencies", new { code = "USD", name = "Dollar", symbol = "$", decimalPlaces = 2 });
        await Create("companies", new { code = "CO", name = "Company", defaultCurrencyId = currency });
        var siteId = await Create("sites", new { code = "MAIN", name = "Main", siteType = "Warehouse", timeZoneId = "UTC" });
        var warehouse = await j.PostWhenReferenceReady("/api/v1/warehouses", new { code = "WH", name = "Warehouse", siteId, warehouseType = "Standard" }, "wh");
        var warehouseId = warehouse.GetProperty("id").GetGuid();
        var storageLocationId = await Create("storage-locations", new { code = "LOC", name = "Location", warehouseId });
        var binId = await Create("bins", new { code = "BIN", name = "Bin", warehouseId, storageLocationId });
        foreach (var (resource, id, filter) in new[] { ("sites", siteId, ""), ("warehouses", warehouseId, $"?siteId={siteId}"), ("bins", binId, $"?warehouseId={warehouseId}") })
        {
            var root = $"/api/v1/{resource}";
            var options = await j.Get(root + "/options" + filter);
            Assert.Equal(id, Assert.Single(options.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
            if (filter != "")
            {
                var wrongParent = filter.Split('=')[0] + "=" + Guid.NewGuid();
                Assert.Empty((await j.Get(root + "/options" + wrongParent)).GetProperty("items").EnumerateArray());
            }
            var hydrated = await j.Post(root + "/hydrate", new { ids = new[] { id } }, resource + "-hydrate", HttpStatusCode.OK);
            Assert.Equal(id, Assert.Single(hydrated.EnumerateArray()).GetProperty("id").GetGuid());
        }
    }

    [Fact]
    public async Task ParentAndChildEtagsReplayLeadTimeEvidenceAndHistoricalSelection()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (path, body) = await Seed(app);
        await Error(client, HttpMethod.Post, path, body, null, 428);
        await Error(client, HttpMethod.Post, path, body, 1, 412);
        var site = await Write(client, path, body, 7, "create");
        Assert.Equal(site.Id, (await Write(client, path, body, 7, "create")).Id);
        Assert.Equal(("Site", 1L, true), (site.Kind, site.Version, site.Validation.IsReady));
        Assert.Equal(body with { IsStocked = true }, site.Stored);
        Assert.Equal(site.Stored with { LeadTimeDays = 12 }, site.Effective);
        Assert.Equal("Part", site.Sources["leadTimeDays"]);
        Assert.Equal(new[] { body.ReferenceId, body.DefaultWarehouseId!.Value }, site.Evidence!.Select(x => x.Id));
        Assert.All(site.Evidence!, x => Assert.Equal(3, x.State.SourceVersion));
        Assert.Equal(site.Id, Assert.Single((await Get<PageResult<PolicyDto>>(client, path)).Items).Id);
        Assert.Equal(new OptionDto(site.Id, "S", "Site", 1, true, null), Assert.Single((await Get<PageResult<OptionDto>>(client, path + "/options")).Items));
        var detail = $"{path}/{site.Id}";
        await Error(client, HttpMethod.Put, detail, body, 8, 412);
        var edit = body with { IsActive = false, LeadTimeDays = 0 };
        var updated = await Write(client, detail, edit, 1, "edit", true);
        Assert.Equal(2, (await Write(client, detail, edit, 1, "edit", true)).Version);
        Assert.Equal((0, "Site"), (updated.Effective.LeadTimeDays, updated.Sources["leadTimeDays"]));
        using var response = await Request(client, HttpMethod.Get, detail, null, apiKey: PartSiteReadKey);
        Assert.Equal("\"2\"", response.Headers.ETag?.Tag);
        Assert.Equal(updated.Stored, (await response.Content.ReadFromJsonAsync<PolicyDto>())!.Stored);
        Assert.Empty((await Get<PageResult<PolicyDto>>(client, path)).Items);
        Assert.False(Assert.Single((await Get<PageResult<OptionDto>>(client, path + "/options?includeInactive=true")).Items).IsSelectable);
        Assert.Equal(updated.Stored, Assert.Single((await Get<PageResult<PolicyDto>>(client, path + $"/hydrate?ids={site.Id}")).Items).Stored);
        await Error(client, HttpMethod.Post, path, body, 9, 422, "DuplicateAssignment", "referenceId");
        await Error(client, HttpMethod.Get, path + "/hydrate", null, null, 422, "Required", "ids");
        await Error(client, HttpMethod.Get, path + "/hydrate?ids=bad", null, null, 422, "InvalidId", "ids");
    }

    [Fact]
    public async Task GrantsAndParentScopeAreIndependent()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (path, body) = await Seed(app);
        var site = await Write(client, path, body, 7, "assign");
        var (foreign, _) = await Seed(app, company: Guid.NewGuid());
        await Error(client, HttpMethod.Get, foreign, null, null, 404, "PartNotFound");
        await Error(client, HttpMethod.Post, foreign, body, 7, 404, "PartNotFound");
        var (other, _) = await Seed(app);
        await Error(client, HttpMethod.Get, other + "/" + site.Id, null, null, 404, "PolicyNotFound");
        await Error(client, HttpMethod.Put, other + "/" + site.Id, body, 1, 404, "PolicyNotFound");
        Assert.Empty((await Get<PageResult<PolicyDto>>(client, other + $"/hydrate?ids={site.Id}")).Items);
        foreach (var suffix in new[] { "", "/options", $"/{site.Id}", $"/hydrate?ids={site.Id}" })
        {
            using var denied = await Request(client, HttpMethod.Get, path + suffix, null, apiKey: PartSiteAssignKey);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
        using var create = await Request(client, HttpMethod.Post, path, body, "denied-create", "\"8\"", PartSiteEditKey);
        using var update = await Request(client, HttpMethod.Put, path + "/" + site.Id, body, "denied-edit", "\"1\"", PartSiteAssignKey);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
    }

    [Fact]
    public async Task StockLimitsAndLifecycleDistinguishBlockedWritesFromDraftIssues()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (path, body) = await Seed(app, status: PartSetupStatus.Active);
        async Task Invalid(PolicySave request, string code, string field) => await Error(client, HttpMethod.Post, path, request, 7, 422, code, field);
        await Invalid(body with { FixedBinId = Guid.NewGuid() }, "WarehousePolicyOnly", "itemSiteId");
        await Invalid(body with { LeadTimeDays = -1 }, "NonnegativeRequired", "leadTimeDays");
        await Invalid(body with { SafetyStockQty = 0.00001m }, "InvalidPrecision", "safetyStockQty");
        await Invalid(body with { MinStockQty = 8, MaxStockQty = 3 }, "InvalidStockRange", "reorderPointQty");
        await Invalid(body with { DefaultWarehouseId = null }, "Required", "defaultWarehouseId");
        await Invalid(body with { DefaultPutawayBinId = body.DefaultPickBinId }, "IncompatibleBin", "defaultPutawayBinId");
        await Invalid(body with { ReferenceId = Guid.NewGuid() }, "ReferenceNotReady", "siteId");
        await Invalid(body with { IsManufacturable = true }, "IncompatibleClassification", "isManufacturable");
        await Write(client, path, body, 7, "active");
        var draft = await Write(client, path, new PolicySave(Guid.NewGuid()), 8, "draft");
        Assert.False(draft.Validation.IsReady);
        Assert.Equal("Unknown", Assert.Single(draft.Evidence!).State.Status);
        var option = Assert.Single((await Get<PageResult<OptionDto>>(client, path + $"/options?ids={draft.Id}")).Items);
        Assert.Equal((false, "ReferenceNotReady"), (option.IsSelectable, option.Reason));
        await Error(client, HttpMethod.Put, path + "/" + draft.Id, body, 1, 422, "DuplicateAssignment", "referenceId");
        var (archived, _) = await Seed(app, status: PartSetupStatus.Archived);
        await Error(client, HttpMethod.Post, archived, body, 7, 409, "Archived");
        var (serial, _) = await Seed(app, serial: SerialTrackingLevel.SerialAtReceipt);
        await Error(client, HttpMethod.Post, serial, body with { MaxStockQty = 1.5m }, 7, 422, "IntegralRequired", "maxStockQty");
        var (service, _) = await Seed(app, product: ItemProductType.Service);
        await Error(client, HttpMethod.Post, service, body, 7, 422, "StockPolicyNotApplicable", "isStocked");
        Assert.False((await Write(client, service, new PolicySave(body.ReferenceId), 7, "service")).Stored.IsStocked);
    }

    [Fact]
    public async Task PublicationFailureRollsBackParentAssignmentAndReceiptThenRetryPublishesOnce()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (path, body) = await Seed(app, status: PartSetupStatus.Active);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailParent AFTER INSERT ON __Erp_OutboxMessages
            WHEN NEW.TypeName LIKE '%PartChangedV1%'
            BEGIN SELECT RAISE(ABORT, 'Test rejected parent'); END;
            """);
        using var failure = await Request(client, HttpMethod.Post, path, body, "rollback", "\"7\"", PartSiteAssignKey);
        Assert.Equal(HttpStatusCode.Conflict, failure.StatusCode);
        Assert.Equal(7, (await db.Set<Item>().AsNoTracking().SingleAsync()).Version);
        Assert.False(await db.Set<ItemSite>().AnyAsync());
        Assert.False(await db.Set<SetupRequestReceipt>().AnyAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailParent");
        var retry = await Write(client, path, body, 7, "rollback");
        Assert.Equal(retry.Id, (await Write(client, path, body, 7, "rollback")).Id);
        var parent = await db.Set<Item>().SingleAsync();
        Assert.Equal((8L, PartSetupStatus.Draft), (parent.Version, parent.SetupStatus));
        Assert.Equal(UserId, (await db.Set<ItemSite>().SingleAsync()).CreatedBy);
        Assert.Single(await db.Set<SetupRequestReceipt>().ToListAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%PartChangedV1%'").SingleAsync());
    }

    private static async Task<(string Path, PolicySave Body)> Seed(TestApplication app, Guid? company = null,
        PartSetupStatus status = PartSetupStatus.Draft, SerialTrackingLevel serial = SerialTrackingLevel.None, ItemProductType product = ItemProductType.Stock)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var owner = company ?? CompanyId;
        var part = new Item
        {
            Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = owner, ItemNumber = Guid.NewGuid().ToString("N"), Name = "Part", Version = 7,
            ItemType = ItemType.Purchased, BaseUomId = Guid.NewGuid(), ProcurementLeadTimeDays = 12, SetupStatus = status,
            SerialTracking = serial, ProductType = product,
            ItemGroup = new ItemGroup { Id = Guid.NewGuid(), CompanyId = owner, TenantId = TenantId, Code = Guid.NewGuid().ToString("N"), Name = "Group", IsActive = true }
        };
        ItemReference Reference(string kind, Guid parent, int? binType = null) => new()
        {
            Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = owner, Kind = kind, Code = kind[..1], Name = kind,
            ParentId = parent, IsActive = true, SourceVersion = 3, BinType = binType
        };
        var site = Reference("Site", owner);
        var warehouse = Reference("Warehouse", site.Id);
        var bin = Reference("Bin", warehouse.Id, 1);
        db.AddRange(part, site, warehouse, bin);
        await db.SaveChangesAsync();
        return ($"/api/v1/inventory/parts/{part.Id}/sites", new(site.Id, DefaultWarehouseId: warehouse.Id, DefaultPickBinId: bin.Id));
    }

    private static async Task<T> Get<T>(HttpClient client, string path)
    {
        using var response = await Request(client, HttpMethod.Get, path, null, apiKey: PartSiteReadKey);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<PolicyDto> Write(HttpClient client, string path, PolicySave body, long version, string key, bool update = false)
    {
        using var response = await Request(client, update ? HttpMethod.Put : HttpMethod.Post, path, body, key, $"\"{version}\"", update ? PartSiteEditKey : PartSiteAssignKey);
        Assert.Equal(update ? HttpStatusCode.OK : HttpStatusCode.Created, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<PolicyDto>())!;
        Assert.Equal($"\"{result.Version}\"", response.Headers.ETag?.Tag);
        if (!update) Assert.Equal($"{path}/{result.Id}", response.Headers.Location?.ToString());
        return result;
    }

    private static async Task Error(HttpClient client, HttpMethod method, string path, object? body, long? version, int status, string? code = null, string? field = null)
    {
        using var response = await Request(client, method, path, body, Guid.NewGuid().ToString(), version.HasValue ? $"\"{version}\"" : null);
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        if (code == null) return;
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, error.GetProperty("code").GetString());
        if (field != null) Assert.Equal(field, error.GetProperty("field").GetString());
    }
}
