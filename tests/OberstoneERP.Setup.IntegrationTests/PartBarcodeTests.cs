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

public sealed class PartBarcodeTests
{
    private const string Parts = "/api/v1/inventory/parts";
    private const string Lookup = Parts + "/by-barcode?barcode=";
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public void DedicatedHandlersOwnBarcodeRoutes()
    {
        var service = typeof(PartSetupService);
        foreach (var name in new[] { "Queries.SearchPartBarcodes", "Queries.GetPartBarcode", "Queries.GetPartBarcodeOptions",
                     "Queries.HydratePartBarcodes", "Commands.CreatePartBarcode", "Commands.UpdatePartBarcode", "Queries.GetPartByBarcode" })
        {
            var handler = service.Assembly.GetType($"{service.Namespace}.{name}Handler");
            Assert.True(handler != null && !handler.IsAbstract && typeof(FastEndpoints.IEndpoint).IsAssignableFrom(handler), name);
        }
        Assert.DoesNotContain(service.GetMethods(), m => m.Name.Contains("Barcode"));
    }

    [Fact]
    public async Task InactiveUpcRoundTripsAndWritesUseDistinctGrantsVersionsAndReplay()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var part = await Seed(app);
        var path = $"{Parts}/{part.Id}/barcodes";
        var body = new BarcodeSave(" 001234567890 ", "UPC_A", 12, IsActive: false, Description: "Case");
        await Error(client, HttpMethod.Post, path, body, 7, 403, EditBarcodeKey);
        await Error(client, HttpMethod.Post, path, body, null, 428, CreateBarcodeKey);
        await Error(client, HttpMethod.Post, path, body, 1, 412, CreateBarcodeKey);
        var row = await Write(client, path, body, 7, "create");
        Assert.Equal(row.Id, (await Write(client, path, body, 7, "create")).Id);
        var detail = $"{path}/{row.Id}";
        Assert.Equal(body with { Barcode = body.Barcode.Trim() }, (await Read<BarcodeDto>(client, detail)).Value);
        foreach (var url in new[] { path, detail, path + "/hydrate?ids=" + row.Id, path + "/options" })
            await Error(client, HttpMethod.Get, url, null, null, 403, EditBarcodeKey);
        await Error(client, HttpMethod.Get, path + "/hydrate", null, null, 422, PartSiteReadKey, "Required");
        await Error(client, HttpMethod.Post, path, body, 8, 422, CreateBarcodeKey, "DuplicateBarcode");
        Assert.Empty((await Read<PageResult<BarcodeDto>>(client, path)).Items);
        Assert.Equal(row.Id, Assert.Single((await Read<PageResult<BarcodeDto>>(client, path + "/hydrate?ids=" + row.Id)).Items).Id);
        Assert.Equal(new OptionDto(row.Id, body.Barcode.Trim(), "Case", 1, false, "Inactive"),
            Assert.Single((await Read<PageResult<OptionDto>>(client, path + "/options?includeInactive=true")).Items));
        await Error(client, HttpMethod.Get, Lookup + body.Barcode.Trim(), null, null, 404, PartSiteReadKey);
        await Error(client, HttpMethod.Put, detail, body, 1, 403, CreateBarcodeKey);
        await Error(client, HttpMethod.Put, detail, body, null, 428, EditBarcodeKey);
        await Error(client, HttpMethod.Put, detail, body, 8, 412, EditBarcodeKey);
        var edit = body with { IsActive = true };
        Assert.Equal(2, (await Write(client, detail, edit, 1, "update", true)).Version);
        Assert.Equal(2, (await Write(client, detail, edit, 1, "update", true)).Version);
        Assert.Equal(9, (await Read<PartDto>(client, $"{Parts}/{part.Id}")).Version);
    }

    [Fact]
    public async Task LookupIsExactReadOnlyAndExcludesHiddenRowsAndParents()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var part = await Seed(app);
        var path = $"{Parts}/{part.Id}/barcodes";
        var row = await Write(client, path, new BarcodeSave(" 00AbC "), 7, "create");
        await Error(client, HttpMethod.Get, Lookup + "00AbC", null, null, 403, CreateBarcodeKey);
        var hit = await Read<JsonElement>(client, Lookup + "%2000AbC%20");
        Assert.Equal(part.Id, hit.GetProperty("part").GetProperty("id").GetGuid());
        Assert.Equal(row.Id, hit.GetProperty("barcode").GetProperty("id").GetGuid());
        Assert.False(hit.GetProperty("isSelectable").GetBoolean());
        await Error(client, HttpMethod.Get, Lookup + "%20", null, null, 422, PartSiteReadKey);
        await Error(client, HttpMethod.Get, Parts + "/by-barcode", null, null, 422, PartSiteReadKey, "InvalidLength");
        await Error(client, HttpMethod.Get, Lookup + new string('1', 101), null, null, 422, PartSiteReadKey, "InvalidLength");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        foreach (var code in new[] { "AbC", "00abc", "00Ab", "unknown" })
            await Error(client, HttpMethod.Get, Lookup + code, null, null, 404, PartSiteReadKey);
        var parent = await db.Set<Item>().SingleAsync();
        var barcode = await db.Set<ItemBarcode>().SingleAsync();
        Assert.Equal(8, parent.Version);
        foreach (var hide in new Action[] { () => barcode.IsDeleted = true, () => barcode.CompanyId = Guid.NewGuid(),
                     () => barcode.TenantId = Guid.NewGuid(), () => parent.CompanyId = Guid.NewGuid(),
                     () => parent.TenantId = Guid.NewGuid(), () => parent.IsDeleted = true, () => parent.SetupStatus = PartSetupStatus.Archived })
        {
            hide();
            await db.SaveChangesAsync();
            await Error(client, HttpMethod.Get, Lookup + "00AbC", null, null, 404, PartSiteReadKey);
            parent.IsDeleted = barcode.IsDeleted = false;
            parent.CompanyId = barcode.CompanyId = CompanyId;
            parent.TenantId = barcode.TenantId = TenantId;
        }
        await Error(client, HttpMethod.Put, path + "/" + row.Id, row.Value, 1, 409, EditBarcodeKey, "Archived");
    }

    [Fact]
    public async Task ReservationsSpanPartsAndPrimaryAndSerialRulesAreEnforced()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = $"{Parts}/{(await Seed(app)).Id}/barcodes";
        var other = $"{Parts}/{(await Seed(app)).Id}/barcodes";
        var body = new BarcodeSave("001", IsPrimary: true);
        await Write(client, path, body, 7, "create");
        await Error(client, HttpMethod.Post, other, body with { Barcode = " 001 " }, 7, 422, CreateBarcodeKey, "DuplicateBarcode");
        await Error(client, HttpMethod.Post, path, body with { Barcode = "002" }, 8, 422, CreateBarcodeKey, "DuplicatePrimary");
        await Error(client, HttpMethod.Post, other, new BarcodeSave("003", Quantity: 1.5m), 7, 422, CreateBarcodeKey, "IntegralRequired");
        await Error(client, HttpMethod.Post, other, new BarcodeSave("003", Quantity: 0), 7, 422, CreateBarcodeKey, "PositiveRequired");
        await Error(client, HttpMethod.Post, other, new BarcodeSave("003", Quantity: 1.00001m), 7, 422, CreateBarcodeKey, "InvalidPrecision");
        await Error(client, HttpMethod.Post, other, new BarcodeSave("003", "0"), 7, 422, CreateBarcodeKey, "InvalidEnum");
        await Error(client, HttpMethod.Post, other, new BarcodeSave("003", Description: new string('x', 201)), 7, 422, CreateBarcodeKey, "InvalidLength");
    }

    [Fact]
    public async Task PublicationFailureRollsBackBarcodeParentAndReceiptAndAllowsRetry()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = $"{Parts}/{(await Seed(app)).Id}/barcodes";
        var body = new BarcodeSave("00+A&/B#");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailPart AFTER INSERT ON __Erp_OutboxMessages
            WHEN NEW.TypeName LIKE '%PartChangedV1%'
            BEGIN SELECT RAISE(ABORT, 'Test rejected parent'); END;
            """);
        using var failure = await Request(client, HttpMethod.Post, path, body, "rollback", "\"7\"", CreateBarcodeKey);
        Assert.Equal(HttpStatusCode.Conflict, failure.StatusCode);
        Assert.Equal(7, (await db.Set<Item>().AsNoTracking().SingleAsync()).Version);
        Assert.False(await db.Set<ItemBarcode>().AnyAsync());
        Assert.False(await db.Set<SetupRequestReceipt>().AnyAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailPart");
        var retry = await Write(client, path, body, 7, "rollback");
        Assert.Equal(retry.Id, (await Write(client, path, body, 7, "rollback")).Id);
        var hit = await Read<PartBarcodeLookupDto>(client, Lookup + Uri.EscapeDataString(body.Barcode));
        Assert.Equal(retry.Id, hit.Barcode.Id);
        Assert.Equal(8, hit.Part.Version);
        Assert.Equal(UserId, (await db.Set<ItemBarcode>().SingleAsync()).CreatedBy);
        Assert.Single(await db.Set<SetupRequestReceipt>().ToListAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%PartChangedV1%'").SingleAsync());
    }

    [Fact]
    public async Task EnablingSerialTrackingRevalidatesOnlyActiveBarcodeQuantities()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var part = await Seed(app, SerialTrackingLevel.None);
        var path = $"{Parts}/{part.Id}";
        var active = await Write(client, path + "/barcodes", new BarcodeSave("fraction", Quantity: 1.5m), 7, "active");
        await Write(client, path + "/barcodes", new BarcodeSave("former", Quantity: 1.5m, IsActive: false), 8, "inactive");
        var change = new PartSave(part.ItemNumber, part.Name, part.ItemGroupId, part.BaseUomId, SerialTracking: "SerialAtReceipt");
        using var response = await Request(client, HttpMethod.Put, path, change, "tracking", "\"9\"", EditPartKey);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<PartDto>())!;
        var scan = await Read<PartBarcodeLookupDto>(client, Lookup + "fraction");
        Assert.False(scan.IsSelectable);
        foreach (var dto in new[] { updated, scan.Part })
        {
            Assert.False(dto.Validation.IsReady);
            var issue = Assert.Single(dto.Validation.Issues.Where(x => x.Code == "IntegralRequired"));
            Assert.Equal($"barcodes[{active.Id}].quantity", issue.Field);
        }
    }

    private static async Task<Item> Seed(TestApplication app, SerialTrackingLevel serial = SerialTrackingLevel.SerialAtReceipt)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var part = new Item
        {
            Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = CompanyId, ItemNumber = Guid.NewGuid().ToString("N"), Name = "Part", Version = 7,
            ItemType = ItemType.Purchased, BaseUomId = Guid.NewGuid(), SerialTracking = serial, IsSetupManaged = true,
            ItemGroup = new ItemGroup { Id = Guid.NewGuid(), CompanyId = CompanyId, TenantId = TenantId, Code = Guid.NewGuid().ToString("N"), Name = "Group", IsActive = true }
        };
        db.Add(part);
        await db.SaveChangesAsync();
        return part;
    }

    private static async Task<T> Read<T>(HttpClient client, string path)
    {
        using var response = await Request(client, HttpMethod.Get, path, null, apiKey: PartSiteReadKey);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<T>())!;
        if (result is BarcodeDto row) Assert.Equal($"\"{row.Version}\"", response.Headers.ETag?.Tag);
        return result;
    }

    private static async Task<BarcodeDto> Write(HttpClient client, string path, BarcodeSave body, long version, string key, bool update = false)
    {
        using var response = await Request(client, update ? HttpMethod.Put : HttpMethod.Post, path, body, key, $"\"{version}\"", update ? EditBarcodeKey : CreateBarcodeKey);
        Assert.Equal(update ? HttpStatusCode.OK : HttpStatusCode.Created, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<BarcodeDto>())!;
        Assert.Equal($"\"{result.Version}\"", response.Headers.ETag?.Tag);
        if (!update) Assert.Equal($"{path}/{result.Id}", response.Headers.Location?.ToString());
        return result;
    }

    private static async Task Error(HttpClient client, HttpMethod method, string path, object? body, long? version, int status, string grant, string? code = null)
    {
        using var response = await Request(client, method, path, body, Guid.NewGuid().ToString(), version.HasValue ? $"\"{version}\"" : null, grant);
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        if (code != null) Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
}
