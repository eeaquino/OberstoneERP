using System.Net;
using System.Net.Http.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Routing;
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

public sealed class PartLifecycleTests
{
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Theory]
    [InlineData("deactivate", PartSetupStatus.Active, PartSetupStatus.Inactive)]
    [InlineData("return-to-draft", PartSetupStatus.Inactive, PartSetupStatus.Draft)]
    [InlineData("archive", PartSetupStatus.Active, PartSetupStatus.Archived)]
    [InlineData("archive", PartSetupStatus.Draft, PartSetupStatus.Archived)]
    [InlineData("archive", PartSetupStatus.Inactive, PartSetupStatus.Archived)]
    public async Task TransitionPublishesOnceAndPreservesLifecycle(string action, PartSetupStatus from, PartSetupStatus to)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var path = await Seed(db, from);
        if (from == PartSetupStatus.Draft)
        {
            using var invalid = await Request(client, HttpMethod.Post, path + "/deactivate", new { reason = "Stop" }, "draft", "\"7\"");
            Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
            Assert.Contains("InvalidTransition", await invalid.Content.ReadAsStringAsync());
        }
        if (from == PartSetupStatus.Active)
        {
            using var invalid = await Request(client, HttpMethod.Post, path + "/return-to-draft", new { }, "active", "\"7\"", EditPartKey);
            Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
            Assert.Contains("InvalidTransition", await invalid.Content.ReadAsStringAsync());
        }
        var grant = action switch { "archive" => ArchivePartKey, "deactivate" => DeactivatePartKey, _ => EditPartKey };
        object body = action == "return-to-draft" ? new { } : new { reason = " " + new string('x', 500) + " " };
        Task<HttpResponseMessage> Send() => Request(client, HttpMethod.Post, path + "/" + action,
            body, "transition", "\"7\"", grant);
        using var response = await Send();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("\"8\"", response.Headers.ETag?.ToString());
        var dto = (await response.Content.ReadFromJsonAsync<PartDto>())!;
        Assert.Equal((to.ToString(), 8L), (dto.SetupStatus, dto.Version));
        using var replay = await Send();
        Assert.Equal(response.StatusCode, replay.StatusCode);
        Assert.Equal(response.Headers.ETag, replay.Headers.ETag);
        Assert.Equal(await response.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());

        string[] invalidActions = to switch
        {
            PartSetupStatus.Archived => ["activate", "deactivate", "archive", "return-to-draft"],
            PartSetupStatus.Draft => ["deactivate", "return-to-draft"],
            _ => ["deactivate"]
        };
        foreach (var next in invalidActions)
        {
            using var invalid = await Request(client, HttpMethod.Post, path + "/" + next, new { reason = "Again" }, "invalid-" + next, "\"8\"");
            Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
            Assert.Contains(to == PartSetupStatus.Archived ? "Archived" : "InvalidTransition", await invalid.Content.ReadAsStringAsync());
        }
        var saved = await db.Set<Item>().AsNoTracking().SingleAsync();
        Assert.Equal((to, 8L, from != PartSetupStatus.Draft), (saved.SetupStatus, saved.Version, saved.HasBeenActivated));
        Assert.Equal(UserId, saved.ModifiedBy);
        Assert.NotNull(saved.ModifiedAt);
        Assert.Equal("Original lifecycle reason", saved.LifecycleChangeReason);
        Assert.Single(await db.Set<SetupRequestReceipt>().ToListAsync());
        var snapshot = Assert.Single(await PartCommandTests.Events(scope.ServiceProvider));
        Assert.Equal((TenantId, CompanyId, saved.Id, 8L), (snapshot.TenantId, snapshot.CompanyId, snapshot.Id, snapshot.Version));
        Assert.Equal(to.ToString(), snapshot.SetupStatus);
        Assert.Equal(to != PartSetupStatus.Archived, snapshot.IsActive);
        Assert.Equal(saved.LifecycleChangeReason, snapshot.LifecycleChangeReason);
    }

    [Theory]
    [InlineData("deactivate")]
    [InlineData("archive")]
    [InlineData("return-to-draft")]
    public async Task RejectedCommandsAndOutboxFailureLeaveNoEffects(string action)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var from = action == "return-to-draft" ? PartSetupStatus.Inactive : PartSetupStatus.Active;
        var path = await Seed(db, from) + "/" + action;
        var foreign = await Seed(db, from, Guid.NewGuid());
        using var hidden = await Request(client, HttpMethod.Post, foreign + "/" + action, new { reason = "Stop" }, "foreign", "\"7\"");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        async Task Reject(HttpStatusCode expected, string? key, string? tag = "\"7\"", string? reason = "Stop", string grant = AdminKey)
        {
            using var response = await Request(client, HttpMethod.Post, path, new { reason }, key, tag, grant);
            Assert.Equal(expected, response.StatusCode);
            if (expected == HttpStatusCode.UnprocessableEntity)
                Assert.Contains("reason", await response.Content.ReadAsStringAsync());
        }
        await Reject(HttpStatusCode.Forbidden, "wrong", grant: action == "archive" ? DeactivatePartKey : ArchivePartKey);
        await Reject(HttpStatusCode.PreconditionRequired, null);
        await Reject(HttpStatusCode.PreconditionRequired, "missing", null);
        await Reject(HttpStatusCode.PreconditionFailed, "stale", "\"6\"");
        if (action != "return-to-draft")
        {
            await Reject(HttpStatusCode.UnprocessableEntity, "empty", reason: null);
            await Reject(HttpStatusCode.UnprocessableEntity, "blank", reason: "   ");
            await Reject(HttpStatusCode.UnprocessableEntity, "long", reason: new string('x', 501));
        }
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectPart AFTER INSERT ON __Erp_OutboxMessages
            WHEN NEW.TypeName LIKE '%PartChangedV1%'
            BEGIN SELECT RAISE(ABORT, 'Test rejected PartChangedV1'); END;
            """);
        await Reject(HttpStatusCode.Conflict, "rollback");
        Assert.All(await db.Set<Item>().AsNoTracking().ToListAsync(), item =>
            Assert.Equal((from, 7L), (item.SetupStatus, item.Version)));
        Assert.Empty(await db.Set<SetupRequestReceipt>().ToListAsync());
        Assert.Empty(await PartCommandTests.Events(scope.ServiceProvider));
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectPart");
        using var retry = await Request(client, HttpMethod.Post, path, new { reason = "Stop" }, "rollback", "\"7\"");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    private static async Task<string> Seed(OberstoneDbContext db, PartSetupStatus status, Guid? company = null)
    {
        var item = new Item
        {
            Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = company ?? CompanyId, ItemNumber = "P", Name = "Part",
            BaseUomId = Guid.NewGuid(), Version = 7, SetupStatus = status, HasBeenActivated = status != PartSetupStatus.Draft,
            LifecycleChangeReason = "Original lifecycle reason",
            ItemGroup = new ItemGroup { Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = company ?? CompanyId, Code = "G", Name = "Group" }
        };
        db.Add(item);
        await db.SaveChangesAsync();
        return $"/api/v1/inventory/parts/{item.Id}";
    }

    [Theory]
    [InlineData("deactivate", "DeactivatePartHandler")]
    [InlineData("archive", "ArchivePartHandler")]
    [InlineData("return-to-draft", "ReturnPartToDraftHandler")]
    public async Task RegisteredPostHasDedicatedTypedOwner(string action, string owner)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var routes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        var route = Assert.Single(routes, r => r.RoutePattern.RawText == $"/api/v1/inventory/parts/{{id:guid}}/{action}"
            && r.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("POST"));
        var definition = Assert.IsType<EndpointDefinition>(route.Metadata.GetMetadata<EndpointDefinition>());
        Assert.Equal($"{typeof(PartSetupService).Namespace}.Commands.{owner}", definition.EndpointType.FullName);
        Assert.True(typeof(Endpoint<ActionSave, PartDto>).IsAssignableFrom(definition.EndpointType));
    }
}
