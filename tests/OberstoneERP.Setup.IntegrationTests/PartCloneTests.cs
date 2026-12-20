using System.Net;
using System.Net.Http.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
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

public sealed class PartCloneTests
{
    private const string Parts = "/api/v1/inventory/parts";
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public async Task RegisteredPostHasDedicatedTypedOwner()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var routes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        var route = Assert.Single(routes, r => r.RoutePattern.RawText == Parts + "/{id:guid}/clone"
            && r.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("POST"));
        var definition = Assert.IsType<EndpointDefinition>(route.Metadata.GetMetadata<EndpointDefinition>());
        Assert.Equal($"{typeof(PartSetupService).Namespace}.Commands.ClonePartHandler", definition.EndpointType.FullName);
        Assert.True(typeof(Endpoint<ActionSave, PartDto>).IsAssignableFrom(definition.EndpointType));
    }

    [Theory]
    [InlineData(PartSetupStatus.Draft)]
    [InlineData(PartSetupStatus.Active)]
    [InlineData(PartSetupStatus.Inactive)]
    [InlineData(PartSetupStatus.Archived)]
    public async Task CloneCopiesOnlyMasterFieldsAndReplaysOnce(PartSetupStatus status)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var source = await Seed(db, status);
        Task<HttpResponseMessage> Send() => Request(client, HttpMethod.Post, $"{Parts}/{source.Id}/clone",
            new ActionSave(Code: " new ", Reason: "Ignored", LifecycleStatus: "OnHold"), "clone", "\"7\"", ClonePartKey);
        using var created = await Send();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = (await created.Content.ReadFromJsonAsync<PartDto>())!;
        Assert.NotEqual(source.Id, draft.Id);
        Assert.Equal(("NEW", "Draft", 1L), (draft.PartNumber, draft.SetupStatus, draft.Version));
        Assert.Equal($"{Parts}/{draft.Id}", created.Headers.Location?.ToString());
        Assert.Equal("\"1\"", created.Headers.ETag?.ToString());
        using var replay = await Send();
        Assert.Equal(created.StatusCode, replay.StatusCode);
        Assert.Equal(created.Headers.Location, replay.Headers.Location);
        Assert.Equal(created.Headers.ETag, replay.Headers.ETag);
        Assert.Equal(await created.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());

        var items = await db.Set<Item>().AsNoTracking().ToListAsync();
        Assert.Equal(2, items.Count);
        var original = Assert.Single(items, x => x.Id == source.Id);
        foreach (var property in db.Entry(source).Properties)
            Assert.Equal(property.CurrentValue, db.Entry(original).Property(property.Metadata.Name).CurrentValue);
        var copy = Assert.Single(items, x => x.Id == draft.Id);
        Assert.Equal(Master(source), Master(copy));
        Assert.True(copy.IsSetupManaged);
        Assert.Equal(UserId, copy.CreatedBy);
        Assert.False(copy.HasBeenActivated);
        Assert.Equal(ItemLifecycleStatus.Active, copy.LifecycleStatus);
        Assert.Null(copy.LifecycleChangeReason);
        Assert.Null(copy.CurrentRevisionId);
        Assert.Null(copy.InventoryAccountId);
        Assert.Null(copy.StandardCost);
        Assert.Equal(0m, copy.UnitCost);
        Assert.Null(copy.ManufacturingLeadTimeDays);
        Assert.Equal(source.Id, (await db.Set<ItemRevision>().SingleAsync()).ItemId);
        Assert.Single(await db.Set<SetupRequestReceipt>().ToListAsync());
        var snapshot = Assert.Single(await PartCommandTests.Events(scope.ServiceProvider));
        Assert.Equal((TenantId, CompanyId, copy.Id, 1L, "Draft"),
            (snapshot.TenantId, snapshot.CompanyId, snapshot.Id, snapshot.Version, snapshot.SetupStatus));
    }

    [Fact]
    public async Task InvalidRequestsAndPublicationFailureLeaveNoWrites()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var source = await Seed(db, PartSetupStatus.Archived);
        var foreign = await Seed(db, PartSetupStatus.Active, Guid.NewGuid());
        async Task Reject(HttpStatusCode status, string? key, string? tag = "\"7\"", string grant = ClonePartKey,
            string? code = "NEW", Guid? id = null, string? error = null)
        {
            using var response = await Request(client, HttpMethod.Post, $"{Parts}/{id ?? source.Id}/clone",
                new ActionSave(Code: code), key, tag, grant);
            Assert.Equal(status, response.StatusCode);
            if (error != null) Assert.Contains(error, await response.Content.ReadAsStringAsync());
        }
        await Reject(HttpStatusCode.Forbidden, "wrong", grant: EditPartKey);
        await Reject(HttpStatusCode.NotFound, "foreign", id: foreign.Id);
        await Reject(HttpStatusCode.PreconditionRequired, null);
        await Reject(HttpStatusCode.PreconditionRequired, "missing", null);
        await Reject(HttpStatusCode.PreconditionFailed, "stale", "\"6\"");
        await Reject(HttpStatusCode.UnprocessableEntity, "blank", code: null, error: "InvalidLength");
        await Reject(HttpStatusCode.UnprocessableEntity, "reserved", code: " old ", error: "DuplicatePartNumber");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectPart AFTER INSERT ON __Erp_OutboxMessages
            WHEN NEW.TypeName LIKE '%PartChangedV1%'
            BEGIN SELECT RAISE(ABORT, 'Test rejected PartChangedV1'); END;
            """);
        await Reject(HttpStatusCode.Conflict, "rollback");
        Assert.Equal(2, await db.Set<Item>().CountAsync());
        Assert.Empty(await db.Set<SetupRequestReceipt>().ToListAsync());
        Assert.Empty(await PartCommandTests.Events(scope.ServiceProvider));
    }

    private static object Master(Item x) => new
    {
        x.Name, x.ItemGroupId, x.BaseUomId, x.ProductFamilyId, x.Description, x.SearchKeywords, x.ItemType,
        x.ProductType, x.PurchaseUomId, x.SalesUomId, x.ProductionUomId, x.SerialTracking, x.LotTracking,
        x.RevisionControl, x.IsShelfLifeControlled, x.ShelfLifeDays, x.MinimumOrderQuantity, x.OrderMultipleQuantity,
        x.ProcurementLeadTimeDays, x.NetWeight, x.GrossWeight, x.Volume, x.CommodityCode, x.CountryOfOrigin, x.DangerousGoodsCode
    };

    private static async Task<Item> Seed(OberstoneDbContext db, PartSetupStatus status, Guid? company = null)
    {
        var item = new Item
        {
            Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = company ?? CompanyId, Version = 7,
            ItemNumber = "OLD", Name = "Gear", Description = "Gear assembly", SearchKeywords = "drive",
            ItemGroup = new ItemGroup { Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = company ?? CompanyId, Code = "G", Name = "Group" },
            ProductFamilyId = Guid.NewGuid(), ItemType = ItemType.Manufactured, BaseUomId = Guid.NewGuid(),
            PurchaseUomId = Guid.NewGuid(), SalesUomId = Guid.NewGuid(), ProductionUomId = Guid.NewGuid(),
            SerialTracking = SerialTrackingLevel.SerialAtReceipt, LotTracking = LotTrackingLevel.LotAtReceipt,
            RevisionControl = RevisionControlMode.RevisionOptional, IsShelfLifeControlled = true, ShelfLifeDays = 25,
            MinimumOrderQuantity = 4, OrderMultipleQuantity = 2, ProcurementLeadTimeDays = 3,
            NetWeight = 1, GrossWeight = 2, Volume = 3, CommodityCode = "123", CountryOfOrigin = "US", DangerousGoodsCode = "UN1234",
            SetupStatus = status, HasBeenActivated = status != PartSetupStatus.Draft,
            LifecycleStatus = ItemLifecycleStatus.Discontinued, LifecycleChangeReason = "Retired",
            InventoryAccountId = Guid.NewGuid(), StandardCost = 10, UnitCost = 11, ManufacturingLeadTimeDays = 12
        };
        db.Add(item);
        var revision = new ItemRevision { Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = item.CompanyId, ItemId = item.Id, RevisionCode = "A" };
        db.Add(revision);
        await db.SaveChangesAsync();
        item.CurrentRevisionId = revision.Id;
        await db.SaveChangesAsync();
        return item;
    }
}
