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

public sealed class PartWarehouseTests
{
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public void ConcreteHandlersOwnAllSixRoutesWithoutPolicyDispatch()
    {
        var service = typeof(PartSetupService);
        foreach (var name in new[] { "Queries.SearchPartWarehouses", "Queries.GetPartWarehouse", "Queries.GetPartWarehouseOptions",
                     "Queries.HydratePartWarehouses", "Commands.CreatePartWarehouse", "Commands.UpdatePartWarehouse" })
        {
            var handler = service.Assembly.GetType($"{service.Namespace}.{name}Handler");
            Assert.True(handler != null && !handler.IsAbstract && typeof(FastEndpoints.IEndpoint).IsAssignableFrom(handler), name);
        }
        Assert.DoesNotContain(service.GetMethods(), m => m.Name is "SaveWarehousePolicy" or "WarehousePolicyList" or "WarehousePolicyGet" or "WarehousePolicyOptions" or "HydrateWarehousePolicies");
    }


    [Fact]
    public async Task ParentAndChildEtagsReplayLeadTimeEvidenceAndHistoricalSelection()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (path, body) = await Seed(app);
        await Error(client, HttpMethod.Post, path, body, null, 428);
        await Error(client, HttpMethod.Post, path, body, 1, 412);
        var assignment = await Write(client, path, body, 7, "create");
        Assert.Equal(assignment.Id, (await Write(client, path, body, 7, "create")).Id);
        Assert.Equal(("Warehouse", 1L, true), (assignment.Kind, assignment.Version, assignment.Validation.IsReady));
        Assert.Equal(body with { IsStocked = true }, assignment.Stored);
        Assert.Equal(assignment.Stored with { LeadTimeDays = 12, IsSellable = false, SafetyStockQty = 2, MinStockQty = 4, ReorderPointQty = 6, MaxStockQty = 10 }, assignment.Effective);
        Assert.Equal("Part", assignment.Sources["leadTimeDays"]);
        Assert.Equal(new[] { body.ReferenceId, body.DefaultPutawayBinId!.Value, body.DefaultPickBinId!.Value, body.DefaultReceivingBinId!.Value, body.DefaultShippingBinId!.Value, body.FixedBinId!.Value }, assignment.Evidence!.Select(x => x.Id));
        Assert.All(assignment.Evidence!, x => Assert.Equal(3, x.State.SourceVersion));
        Assert.Equal(assignment.Id, Assert.Single((await Get<PageResult<PolicyDto>>(client, path)).Items).Id);
        Assert.Equal(new OptionDto(assignment.Id, "W", "Warehouse", 1, true, null), Assert.Single((await Get<PageResult<OptionDto>>(client, path + "/options")).Items));
        var detail = $"{path}/{assignment.Id}";
        await Error(client, HttpMethod.Put, detail, body, 8, 412);
        var edit = body with { IsActive = false, SafetyStockQty = 0, MinStockQty = 0, PickStrategy = null, PutawayStrategy = null, FixedBinId = null };
        var updated = await Write(client, detail, edit, 1, "edit", true);
        Assert.Equal(2, (await Write(client, detail, edit, 1, "edit", true)).Version);
        Assert.Equal(edit with { IsStocked = true }, updated.Stored);
        Assert.Equal((0m, "Warehouse"), (updated.Effective.SafetyStockQty, updated.Sources["safetyStockQty"]));
        Assert.Equal((0m, "Warehouse"), (updated.Effective.MinStockQty, updated.Sources["minStockQty"]));
        Assert.Equal((6m, "Site"), (updated.Effective.ReorderPointQty, updated.Sources["reorderPointQty"]));
        using var response = await Request(client, HttpMethod.Get, detail, null, apiKey: PartSiteReadKey);
        Assert.Equal("\"2\"", response.Headers.ETag?.Tag);
        Assert.Equal(updated.Stored, (await response.Content.ReadFromJsonAsync<PolicyDto>())!.Stored);
        Assert.Empty((await Get<PageResult<PolicyDto>>(client, path)).Items);
        Assert.False(Assert.Single((await Get<PageResult<OptionDto>>(client, path + "/options?includeInactive=true")).Items).IsSelectable);
        Assert.Equal(updated.Stored, Assert.Single((await Get<PageResult<PolicyDto>>(client, path + $"/hydrate?ids={assignment.Id}")).Items).Stored);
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
        var assignment = await Write(client, path, body, 7, "assign");
        var (foreign, _) = await Seed(app, company: Guid.NewGuid());
        await Error(client, HttpMethod.Get, foreign, null, null, 404, "PartNotFound");
        await Error(client, HttpMethod.Post, foreign, body, 7, 404, "PartNotFound");
        var (other, otherBody) = await Seed(app);
        await Error(client, HttpMethod.Get, other + "/" + assignment.Id, null, null, 404, "PolicyNotFound");
        await Error(client, HttpMethod.Put, other + "/" + assignment.Id, otherBody, 1, 404, "PolicyNotFound");
        await Error(client, HttpMethod.Post, other, body, 7, 422, "ReferenceNotReady", "itemSiteId");
        Assert.Empty((await Get<PageResult<PolicyDto>>(client, other + $"/hydrate?ids={assignment.Id}")).Items);
        foreach (var suffix in new[] { "", "/options", $"/{assignment.Id}", $"/hydrate?ids={assignment.Id}" })
        {
            using var denied = await Request(client, HttpMethod.Get, path + suffix, null, apiKey: PartSiteAssignKey);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
        using var create = await Request(client, HttpMethod.Post, path, body, "denied-create", "\"8\"", PartSiteEditKey);
        using var update = await Request(client, HttpMethod.Put, path + "/" + assignment.Id, body, "denied-edit", "\"1\"", PartSiteAssignKey);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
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
        Assert.False(await db.Set<ItemWarehouse>().AnyAsync());
        Assert.False(await db.Set<SetupRequestReceipt>().AnyAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailParent");
        var retry = await Write(client, path, body, 7, "rollback");
        Assert.Equal(retry.Id, (await Write(client, path, body, 7, "rollback")).Id);
        var parent = await db.Set<Item>().SingleAsync();
        Assert.Equal((8L, PartSetupStatus.Draft), (parent.Version, parent.SetupStatus));
        Assert.Equal(UserId, (await db.Set<ItemWarehouse>().SingleAsync()).CreatedBy);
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
        var assignment = new ItemSite
        {
            Id = Guid.NewGuid(), CompanyId = owner, TenantId = TenantId, SiteId = site.Id, ItemId = part.Id,
            IsActive = true, IsStocked = true, IsPurchasable = true, IsSellable = false, DefaultWarehouseId = warehouse.Id,
            SafetyStockQty = 2, MinStockQty = 4, ReorderPointQty = 6, MaxStockQty = 10
        };
        var putaway = Reference("Bin", warehouse.Id, 2);
        var pick = Reference("Bin", warehouse.Id, 1);
        var receiving = Reference("Bin", warehouse.Id, 3);
        var shipping = Reference("Bin", warehouse.Id, 4);
        var fixedBin = Reference("Bin", warehouse.Id, 9);
        db.AddRange(part, site, assignment, warehouse, putaway, pick, receiving, shipping, fixedBin);
        await db.SaveChangesAsync();
        return ($"/api/v1/inventory/parts/{part.Id}/warehouses", new(warehouse.Id, assignment.Id,
            DefaultPutawayBinId: putaway.Id, DefaultPickBinId: pick.Id, DefaultReceivingBinId: receiving.Id,
            DefaultShippingBinId: shipping.Id, FixedBinId: fixedBin.Id, PickStrategy: "FIFO", PutawayStrategy: "FixedBin"));
    }

    [Fact]
    public async Task ActiveChecksAllBinUsesAndSiteOwnershipWhileDraftRetainsReferenceIssues()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (path, body) = await Seed(app, status: PartSetupStatus.Active);
        async Task Invalid(PolicySave request, string code, string field) => await Error(client, HttpMethod.Post, path, request, 7, 422, code, field);
        await Invalid(body with { ItemSiteId = null }, "Required", "itemSiteId");
        await Invalid(body with { IsSellable = false }, "OwnedBySite", "isPurchasable");
        await Invalid(body with { DefaultWarehouseId = body.ReferenceId }, "OwnedBySite", "leadTimeDays");
        await Invalid(body with { LeadTimeDays = 0 }, "OwnedBySite", "leadTimeDays");
        await Invalid(body with { SafetyStockQty = 0.00001m }, "InvalidPrecision", "safetyStockQty");
        await Invalid(body with { MinStockQty = -1 }, "NonnegativeRequired", "minStockQty");
        await Invalid(body with { PickStrategy = "0" }, "InvalidEnum", "pickStrategy");
        await Invalid(body with { PutawayStrategy = "fixedbin" }, "InvalidEnum", "putawayStrategy");
        await Invalid(body with { DefaultPutawayBinId = body.DefaultPickBinId }, "IncompatibleBin", "defaultPutawayBinId");
        await Invalid(body with { DefaultPickBinId = body.DefaultPutawayBinId }, "IncompatibleBin", "defaultPickBinId");
        await Invalid(body with { DefaultReceivingBinId = body.DefaultShippingBinId }, "IncompatibleBin", "defaultReceivingBinId");
        await Invalid(body with { DefaultShippingBinId = body.DefaultReceivingBinId }, "IncompatibleBin", "defaultShippingBinId");
        await Invalid(body with { FixedBinId = body.DefaultPickBinId }, "IncompatibleBin", "fixedBinId");
        var unknown = new PolicySave(Guid.NewGuid(), body.ItemSiteId);
        await Invalid(unknown, "ReferenceNotReady", "warehouseId");
        var saved = await Write(client, path, body, 7, "active");
        await Error(client, HttpMethod.Post, path, unknown with { MaxStockQty = 5 }, 8, 422, "InvalidStockRange", "reorderPointQty");
        await Error(client, HttpMethod.Put, path + "/" + saved.Id, body with { MinStockQty = 7 }, 1, 422, "InvalidStockRange", "reorderPointQty");
        var draft = await Write(client, path, unknown, 8, "draft");
        Assert.False(draft.Validation.IsReady);
        Assert.Equal("Unknown", Assert.Single(draft.Evidence!).State.Status);
        var option = Assert.Single((await Get<PageResult<OptionDto>>(client, path + $"/options?ids={draft.Id}")).Items);
        Assert.Equal((false, "ReferenceNotReady"), (option.IsSelectable, option.Reason));
        await Error(client, HttpMethod.Put, path + "/" + draft.Id, body, 1, 422, "DuplicateAssignment", "referenceId");
    }

    [Fact]
    public async Task ParentLifecycleAndSerialTrackingConstrainWrites()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var (archived, body) = await Seed(app, status: PartSetupStatus.Archived);
        await Error(client, HttpMethod.Post, archived, body, 7, 409, "Archived");
        var (serial, tracked) = await Seed(app, serial: SerialTrackingLevel.SerialAtReceipt);
        await Error(client, HttpMethod.Post, serial, tracked with { MaxStockQty = 11.5m }, 7, 422, "IntegralRequired", "maxStockQty");
        var (service, nonstock) = await Seed(app, product: ItemProductType.Service);
        await Error(client, HttpMethod.Post, service, nonstock, 7, 422, "StockPolicyNotApplicable", "isStocked");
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
