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

public sealed class PartReadinessTests
{
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Theory]
    [InlineData("validate", "Queries.ValidatePartHandler", typeof(Endpoint<ListRequest, PartDto>))]
    [InlineData("activate", "Commands.ActivatePartHandler", typeof(Endpoint<ActionSave, PartDto>))]
    public async Task RegisteredPostHasDedicatedTypedOwner(string action, string owner, Type contract)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var routes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        var route = Assert.Single(routes, r => r.RoutePattern.RawText == $"/api/v1/inventory/parts/{{id:guid}}/{action}"
            && r.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("POST"));
        var definition = Assert.IsType<EndpointDefinition>(route.Metadata.GetMetadata<EndpointDefinition>());
        Assert.Equal($"{typeof(PartSetupService).Namespace}.{owner}", definition.EndpointType.FullName);
        Assert.True(contract.IsAssignableFrom(definition.EndpointType));
    }

    [Fact]
    public async Task ValidationIsReadOnlyAndBlockedActivationNeverCommits()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app, CompanyId);
        using var forbidden = await Request(client, HttpMethod.Post, path + "/validate", new { }, apiKey: ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var validation = await Request(client, HttpMethod.Post, path + "/validate", new { }, apiKey: PartSiteReadKey);
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        var draft = (await validation.Content.ReadFromJsonAsync<PartDto>())!;
        Assert.Equal(("Draft", 7L, false), (draft.SetupStatus, draft.Version, draft.Validation.IsReady));
        Assert.Contains(draft.Validation.Issues, issue => issue.Field == "accounting");

        async Task Reject(HttpStatusCode expected, string? key, string? tag, string apiKey = AdminKey)
        {
            using var response = await Request(client, HttpMethod.Post, path + "/activate", new { }, key, tag, apiKey);
            Assert.Equal(expected, response.StatusCode);
            if (expected == HttpStatusCode.UnprocessableEntity)
                Assert.Contains(draft.Validation.Issues[0].Code, await response.Content.ReadAsStringAsync());
        }
        await Reject(HttpStatusCode.Forbidden, "reader", "\"7\"", PartSiteReadKey);
        await Reject(HttpStatusCode.PreconditionRequired, null, "\"7\"");
        await Reject(HttpStatusCode.PreconditionRequired, "missing", null);
        await Reject(HttpStatusCode.PreconditionFailed, "stale", "\"6\"");
        await Reject(HttpStatusCode.UnprocessableEntity, "blocked", "\"7\"");

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var item = await db.Set<Item>().SingleAsync();
        Assert.Equal((PartSetupStatus.Draft, 7L, false), (item.SetupStatus, item.Version, item.HasBeenActivated));
        Assert.Empty(await db.Set<SetupRequestReceipt>().ToListAsync());
        Assert.Empty(await db.Set<ItemActivationSelectionGuard>().ToListAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM __Erp_OutboxMessages").SingleAsync());
    }

    [Fact]
    public async Task OtherCompanyPartIsNotVisibleToEitherPost()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app, Guid.NewGuid());
        using var validation = await Request(client, HttpMethod.Post, path + "/validate", new { });
        using var activation = await Request(client, HttpMethod.Post, path + "/activate", new { }, "foreign", "\"7\"");
        Assert.Equal(HttpStatusCode.NotFound, validation.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, activation.StatusCode);
    }

    private static async Task<string> Seed(TestApplication app, Guid company)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var part = new Item
        {
            Id = Guid.NewGuid(), TenantId = TenantId, CompanyId = company, ItemNumber = "TEST", Name = "Part", Version = 7,
            ItemType = ItemType.Purchased, BaseUomId = Guid.NewGuid(), SetupStatus = PartSetupStatus.Draft,
            ItemGroup = new ItemGroup { Id = Guid.NewGuid(), CompanyId = company, TenantId = TenantId, Code = "G", Name = "Group", IsActive = true }
        };
        db.Add(part);
        await db.SaveChangesAsync();
        return $"/api/v1/inventory/parts/{part.Id}";
    }
}
