using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using Xunit;
using static OberstoneERP.Tests.HttpJourneyTests;

namespace OberstoneERP.Tests;

public sealed class PartCommandTests
{
    private const string Parts = "/api/v1/inventory/parts";

    [Fact]
    public async Task CreateNormalizesDraftAndPublishesOnceEvenOnReplay()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var group = Group();
        db.Add(group);
        await db.SaveChangesAsync();
        var body = new PartSave(" p-01 ", " Gear ", group.Id, Guid.NewGuid(), CountryOfOrigin: " us ");

        using var created = await Request(client, HttpMethod.Post, Parts, body, "create");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = (await created.Content.ReadFromJsonAsync<PartDto>())!;
        Assert.Equal($"{Parts}/{draft.Id}", created.Headers.Location?.ToString());
        Assert.Equal("\"1\"", created.Headers.ETag?.ToString());
        Assert.Equal(1, draft.Version);
        Assert.Equal("Draft", draft.SetupStatus);
        Assert.Equal("P-01", draft.PartNumber);
        Assert.Equal("Gear", draft.Name);
        Assert.Equal("US", draft.CountryOfOrigin);
        Assert.False(draft.Validation.IsReady);
        Assert.Contains(draft.Validation.Issues, issue => issue.Field == "baseUomId" && issue.Code == "ReferenceNotReady");

        using var replay = await Request(client, HttpMethod.Post, Parts, body, "create");
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(created.Headers.Location, replay.Headers.Location);
        var saved = await db.Set<Item>().AsNoTracking().SingleAsync();
        Assert.Equal(TestApplication.UserId, saved.CreatedBy);
        Assert.True(saved.IsSetupManaged);
        await AssertSnapshot(scope.ServiceProvider, draft);
    }

    [Fact]
    public async Task UpdateReturnsActivePartToDraftAndPublishesNextVersion()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var item = await SeedPart(db, Group(), PartSetupStatus.Active);
        using var response = await Request(client, HttpMethod.Put, $"{Parts}/{item.Id}", Edit(item), ifMatch: "\"7\"");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("\"8\"", response.Headers.ETag?.ToString());
        var draft = (await response.Content.ReadFromJsonAsync<PartDto>())!;
        Assert.Equal(item.Id, draft.Id);
        Assert.Equal(8, draft.Version);
        Assert.Equal("Draft", draft.SetupStatus);
        Assert.Equal("Updated", draft.Name);
        var saved = await db.Set<Item>().AsNoTracking().SingleAsync();
        Assert.Equal(PartSetupStatus.Draft, saved.SetupStatus);
        Assert.Equal(8, saved.Version);
        Assert.Equal(TestApplication.UserId, saved.ModifiedBy);
        await AssertSnapshot(scope.ServiceProvider, draft);
    }

    [Fact]
    public async Task UpdateChecksPermissionThenVersionBeforeArchiveGuard()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var item = await SeedPart(db, Group(), PartSetupStatus.Archived);
        var path = $"{Parts}/{item.Id}";
        using var denied = await Request(client, HttpMethod.Put, path, Edit(item), apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var missing = await Request(client, HttpMethod.Put, path, Edit(item));
        Assert.Equal((HttpStatusCode)428, missing.StatusCode);
        using var stale = await Request(client, HttpMethod.Put, path, Edit(item), ifMatch: "\"6\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var archived = await Request(client, HttpMethod.Put, path, Edit(item), ifMatch: "\"7\"");
        Assert.Equal(HttpStatusCode.Conflict, archived.StatusCode);
        Assert.Equal("Archived", (await archived.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Empty(await Events(scope.ServiceProvider));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForeignPartsStayHiddenAndForeignGroupsCannotBeAssigned(bool otherTenant)
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var group = Group();
        if (otherTenant) group.TenantId = Guid.NewGuid();
        else group.CompanyId = Guid.NewGuid();
        var item = await SeedPart(db, group, PartSetupStatus.Draft);
        using var denied = await Request(client, HttpMethod.Post, Parts, Edit(item), "denied", apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var create = await Request(client, HttpMethod.Post, Parts, Edit(item), "foreign");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, create.StatusCode);
        var problem = await create.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ReferenceNotReady", problem.GetProperty("code").GetString());
        Assert.Equal("itemGroupId", problem.GetProperty("field").GetString());
        using var update = await Request(client, HttpMethod.Put, $"{Parts}/{item.Id}", Edit(item), ifMatch: "\"7\"");
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Empty(await Events(scope.ServiceProvider));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OutboxInsertFailureRollsBackPartAndReceiptAndAllowsRetry(bool create)
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var group = Group();
        var item = create ? null : await SeedPart(db, group, PartSetupStatus.Active);
        if (create)
        {
            db.Add(group);
            await db.SaveChangesAsync();
        }

        var body = item is null ? new PartSave("P-01", "Created", group.Id, Guid.NewGuid()) : Edit(item);
        Task<HttpResponseMessage> SendCommand() => item is null
            ? Request(client, HttpMethod.Post, Parts, body, "rollback")
            : Request(client, HttpMethod.Put, $"{Parts}/{item.Id}", body, "rollback", ifMatch: "\"7\"");

        // Fail only after the real publisher tries to insert its snapshot into this test's SQLite database.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectPart AFTER INSERT ON __Erp_OutboxMessages
            WHEN NEW.TypeName LIKE '%PartChangedV1%'
            BEGIN SELECT RAISE(ABORT, 'Test rejected PartChangedV1'); END;
            """);
        using var failed = await SendCommand();
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        var problem = await failed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DatabaseConstraintConflict", problem.GetProperty("code").GetString());
        Assert.Empty(await db.Set<SetupRequestReceipt>().AsNoTracking().ToListAsync());
        Assert.Empty(await Events(scope.ServiceProvider));
        var items = await db.Set<Item>().AsNoTracking().ToListAsync();
        if (create)
            Assert.Empty(items);
        else
        {
            var original = Assert.Single(items);
            Assert.Equal(item!.Id, original.Id);
            Assert.Equal(7, original.Version);
            Assert.Equal("Original", original.Name);
            Assert.Equal(PartSetupStatus.Active, original.SetupStatus);
        }

        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectPart");
        using var retry = await SendCommand();
        Assert.Equal(create ? HttpStatusCode.Created : HttpStatusCode.OK, retry.StatusCode);
        var draft = (await retry.Content.ReadFromJsonAsync<PartDto>())!;
        var saved = await db.Set<Item>().AsNoTracking().SingleAsync();
        Assert.Equal(draft.Id, saved.Id);
        Assert.Equal(body.Name, saved.Name);
        Assert.Equal(create ? 1 : 8, saved.Version);
        var receipt = await db.Set<SetupRequestReceipt>().AsNoTracking().SingleAsync();
        Assert.Equal((int)retry.StatusCode, receipt.StatusCode);
        await AssertSnapshot(scope.ServiceProvider, draft);
    }

    [Fact]
    public async Task OpenApiIncludesEachCommandOnce()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        using var response = await Request(client, HttpMethod.Get, "/openapi/v1.json", null);
        response.EnsureSuccessStatusCode();
        var paths = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paths");
        Assert.Single(paths.GetProperty(Parts).EnumerateObject(), operation => operation.Name == "post");
        Assert.Single(paths.GetProperty(Parts + "/{id}").EnumerateObject(), operation => operation.Name == "put");
    }

    [Theory]
    [InlineData("CreatePartHandler")]
    [InlineData("UpdatePartHandler")]
    public void UniqueCommandHandlers(string name) =>
        Assert.Single(typeof(PartSetupService).Assembly.GetTypes(), type => type.Name == name);

    private static HttpClient CreateClient(TestApplication app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static ItemGroup Group() => new()
    {
        Id = Guid.NewGuid(), TenantId = TestApplication.TenantId, CompanyId = TestApplication.CompanyId,
        Code = "RAW", Name = "Materials"
    };

    private static async Task<Item> SeedPart(OberstoneDbContext db, ItemGroup group, PartSetupStatus status)
    {
        var item = new Item
        {
            Id = Guid.NewGuid(), TenantId = group.TenantId, CompanyId = group.CompanyId, ItemGroup = group,
            ItemNumber = "P-01", Name = "Original", BaseUomId = Guid.NewGuid(), Version = 7, SetupStatus = status
        };
        db.Add(item);
        await db.SaveChangesAsync();
        return item;
    }

    private static PartSave Edit(Item item) => new(item.ItemNumber, "Updated", item.ItemGroupId, item.BaseUomId);

    private static async Task AssertSnapshot(IServiceProvider services, PartDto draft)
    {
        var snapshot = Assert.Single(await Events(services));
        Assert.NotEqual(Guid.Empty, snapshot.EventId);
        Assert.Equal(TestApplication.TenantId, snapshot.TenantId);
        Assert.Equal(TestApplication.CompanyId, snapshot.CompanyId);
        Assert.Equal(draft.Id, snapshot.Id);
        Assert.Equal(draft.Version, snapshot.Version);
        Assert.Equal(draft.PartNumber, snapshot.PartNumber);
        Assert.Equal(draft.Name, snapshot.Name);
        Assert.Equal(draft.SetupStatus, snapshot.SetupStatus);
        Assert.Equal(draft.BaseUomId, snapshot.BaseUomId);
        Assert.Equal(draft.ItemGroupId, snapshot.ItemGroupId);
        Assert.Equivalent(draft.Capabilities, snapshot.Capabilities, strict: true);
        Assert.True(snapshot.IsActive);
    }

    internal static async Task<List<PartChangedV1>> Events(IServiceProvider services)
    {
        var db = services.GetRequiredService<OberstoneDbContext>();
        var serializer = services.GetRequiredService<IEventSerializer>();
        var payloads = await db.Database.SqlQueryRaw<byte[]>(
            "SELECT Payload AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%PartChangedV1%'").ToListAsync();
        return payloads.Select(payload => serializer.DeserializePayload<PartChangedV1>(payload)!).ToList();
    }
}
