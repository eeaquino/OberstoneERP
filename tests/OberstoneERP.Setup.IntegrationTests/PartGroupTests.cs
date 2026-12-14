using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using Xunit;
using static OberstoneERP.Tests.HttpJourneyTests;

namespace OberstoneERP.Tests;

public sealed class PartGroupTests
{
    private const string Groups = "/api/v1/inventory/item-groups";
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public async Task PutChecksVersionBeforeRequiringDedicatedArchive()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var group = await Create(client, new("RAW", "Materials"));
        var path = $"{Groups}/{group.Id}";
        var body = new CatalogSave("RAW", "Edited", IsActive: false);
        using var missing = await Request(client, HttpMethod.Put, path, body);
        Assert.Equal((HttpStatusCode)428, missing.StatusCode);
        using var stale = await Request(client, HttpMethod.Put, path, body, ifMatch: "\"2\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var bypass = await Request(client, HttpMethod.Put, path, body, ifMatch: "\"1\"");
        await Problem(bypass, "ArchiveRequired", "isActive");
        Assert.Equal(group, await Get<CatalogDto>(client, $"/{group.Id}"));
    }

    [Fact]
    public async Task ArchiveRequiresPermissionReasonAndVersionAndReplaysOnce()
    {
        await using var app = new TestApplication();
        await using var host = app.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:DevelopmentIdentities:1:Permissions:0"] = "Inventory.Items.Groups.Edit"
            })));
        using var client = host.CreateClient(Options);
        var group = await Create(client, new(" raw ", " Materials ", " Desc "));
        Assert.Equal("RAW", group.Code);
        Assert.Equal("Materials", group.Name);
        Assert.Equal("Desc", group.Description);
        var path = $"{Groups}/{group.Id}/archive";
        var body = new ActionSave("Retired");
        using var denied = await Request(client, HttpMethod.Post, path, body, "denied", "\"1\"", TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var invalid = await Request(client, HttpMethod.Post, path, new ActionSave(" "), "invalid", "\"1\"");
        await Problem(invalid, "InvalidLength", "reason");
        using var stale = await Request(client, HttpMethod.Post, path, body, "stale", "\"3\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        for (var i = 0; i < 2; i++)
        {
            using var archive = await Request(client, HttpMethod.Post, path, body, "archive", "\"1\"");
            Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
            Assert.Equal("\"2\"", archive.Headers.ETag?.ToString());
            Assert.False((await archive.Content.ReadFromJsonAsync<CatalogDto>())!.IsActive);
        }
        using var outdated = await Request(client, HttpMethod.Post, path, body, "outdated", "\"1\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, outdated.StatusCode);
        using var repeated = await Request(client, HttpMethod.Post, path, body, "repeat", "\"2\"");
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal("AlreadyArchived", (await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var edit = await Request(client, HttpMethod.Put, $"{Groups}/{group.Id}", new CatalogSave("RAW", "Restored"),
            ifMatch: "\"2\"", apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal("\"3\"", edit.Headers.ETag?.ToString());
        using var detail = await Request(client, HttpMethod.Get, $"{Groups}/{group.Id}", null);
        Assert.Equal("\"3\"", detail.Headers.ETag?.ToString());
        Assert.True((await detail.Content.ReadFromJsonAsync<CatalogDto>())!.IsActive);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var serializer = scope.ServiceProvider.GetRequiredService<IEventSerializer>();
        var payloads = await db.Database.SqlQueryRaw<byte[]>(
            "SELECT Payload AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%ItemGroupChangedV1%'").ToListAsync();
        var events = payloads.Select(x => serializer.DeserializePayload<ItemGroupChangedV1>(x)!).OrderBy(x => x.Version).ToArray();
        Assert.Equal(new long[] { 1, 2, 3 }, events.Select(x => x.Version));
        Assert.Equal(new[] { true, false, true }, events.Select(x => x.IsActive));
        Assert.All(events, x =>
        {
            Assert.Equal(group.Id, x.Id);
            Assert.Equal(TestApplication.TenantId, x.TenantId);
            Assert.Equal(TestApplication.CompanyId, x.CompanyId);
        });
    }

    [Fact]
    public async Task SearchOptionsAndHydrationPreserveSelectionPagingAndLimits()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await Create(client, new("B", "Materials"));
        var first = await Create(client, new("A", "Materials"));
        var inactive = await Create(client, new("C", "Historical", IsActive: false));
        var page = await Get<PageResult<CatalogDto>>(client, "?search=MaTer&pageSize=1");
        Assert.Equal(first, Assert.Single(page.Items));
        Assert.True(page.HasMore);
        var options = await Get<PageResult<OptionDto>>(client, "/options");
        Assert.Equal(new[] { "A", "B" }, options.Items.Select(x => x.Code));
        var historical = Assert.Single((await Get<PageResult<OptionDto>>(client, $"/options?includeInactive=true&ids={inactive.Id}")).Items);
        Assert.False(historical.IsSelectable);
        Assert.Equal("Inactive.", historical.Reason);
        Assert.Equal(inactive, Assert.Single((await Get<PageResult<CatalogDto>>(client, $"/hydrate?ids={inactive.Id}")).Items));
        using var missing = await Request(client, HttpMethod.Get, Groups + "/hydrate", null);
        await Problem(missing, "Required", "ids");
        using var excessive = await Request(client, HttpMethod.Get, Groups + "/hydrate?ids=" + string.Join(',', Enumerable.Repeat(first.Id, 101)), null);
        await Problem(excessive, "TooManyIds", "ids");
        using var duplicate = await Request(client, HttpMethod.Post, Groups, new CatalogSave(" c ", "Reserved"), "duplicate");
        await Problem(duplicate, "DuplicateGroupCode", "code");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ParentChangesRequireALeafEvenWhenChildrenAreInactive(bool active)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var root = await Create(client, new("ROOT", "Root"));
        var branch = await Create(client, new("BRANCH", "Branch", ParentId: root.Id));
        var leaf = await Create(client, new("LEAF", "Leaf", ParentId: branch.Id, IsActive: active));
        var path = $"{Groups}/{branch.Id}";
        using var rejected = await Request(client, HttpMethod.Put, path, new CatalogSave("BRANCH", "Moved"), ifMatch: "\"1\"");
        await Problem(rejected, "GroupHasChildren", "parentId");
        Assert.Equal(branch, await Get<CatalogDto>(client, $"/{branch.Id}"));

        using var rename = await Request(client, HttpMethod.Put, path,
            new CatalogSave("BRANCH", "Renamed", ParentId: root.Id), ifMatch: "\"1\"");
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        Assert.Equal("\"2\"", rename.Headers.ETag?.ToString());
        using var moved = await Request(client, HttpMethod.Put, $"{Groups}/{leaf.Id}",
            new CatalogSave("LEAF", "Leaf", ParentId: root.Id, IsActive: active), ifMatch: "\"1\"");
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(leaf with { ParentId = root.Id, Version = 2 }, await Get<CatalogDto>(client, $"/{leaf.Id}"));
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        Assert.Equal(1, (await db.Set<ItemGroup>().SingleAsync(x => x.Id == leaf.Id)).Level);
    }

    [Fact]
    public async Task TreeShowsDirectChildrenAndImpactIncludesRootAndDescendantParts()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var root = await Create(client, new("ROOT", "Root"));
        var child = await Create(client, new("B", "Child", ParentId: root.Id));
        var leaf = await Create(client, new("A", "Leaf", ParentId: child.Id));
        var inactive = await Create(client, new("C", "Historical", ParentId: root.Id, IsActive: false));
        Assert.Equal(root, Assert.Single((await Get<PageResult<CatalogDto>>(client, "/tree")).Items));
        Assert.Equal(child, Assert.Single((await Get<PageResult<CatalogDto>>(client, $"/tree?parentId={root.Id}")).Items));
        var descendants = await Get<PageResult<CatalogDto>>(client, $"/{root.Id}/descendants?includeInactive=true");
        Assert.Equal(new[] { leaf, child, inactive }, descendants.Items);
        using var cycle = await Request(client, HttpMethod.Put, $"{Groups}/{root.Id}", new CatalogSave("ROOT", "Root", ParentId: leaf.Id), ifMatch: "\"1\"");
        await Problem(cycle, "GroupCycle", "parentId");
        using var invalid = await Request(client, HttpMethod.Post, Groups, new CatalogSave("BAD", "Bad", ParentId: inactive.Id), "invalid");
        await Problem(invalid, "InactiveReference", "parentId");
        foreach (var (number, group) in new[] { ("P2", root), ("P1", leaf) })
        {
            using var created = await Request(client, HttpMethod.Post, "/api/v1/inventory/parts", new PartSave(number, number, group.Id, Guid.NewGuid()), number);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }
        var affected = await Get<PageResult<PartDto>>(client, $"/{root.Id}/affected-parts");
        Assert.Equal(new[] { "P1", "P2" }, affected.Items.Select(x => x.PartNumber));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForeignScopeIsHiddenAndCannotBeAssignedOrChanged(bool otherTenant)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var foreign = new ItemGroup
        {
            Id = Guid.NewGuid(), Code = "FOREIGN", Name = "Foreign", Version = 1,
            TenantId = otherTenant ? Guid.NewGuid() : TestApplication.TenantId,
            CompanyId = otherTenant ? TestApplication.CompanyId : Guid.NewGuid()
        };
        db.Add(foreign);
        await db.SaveChangesAsync();
        var id = foreign.Id;
        Assert.Empty((await Get<PageResult<CatalogDto>>(client, $"/hydrate?ids={id}")).Items);
        foreach (var suffix in new[] { $"/{id}", $"/tree?parentId={id}", $"/{id}/descendants", $"/{id}/affected-parts" })
        {
            using var response = await Request(client, HttpMethod.Get, Groups + suffix, null);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        using var create = await Request(client, HttpMethod.Post, Groups, new CatalogSave("NEW", "New", ParentId: id), "foreign");
        await Problem(create, "ReferenceNotReady", "parentId");
        using var edit = await Request(client, HttpMethod.Put, $"{Groups}/{id}", new CatalogSave("NEW", "New"), ifMatch: "\"1\"");
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        using var archive = await Request(client, HttpMethod.Post, $"{Groups}/{id}/archive", new ActionSave("Old"), "archive", "\"1\"");
        Assert.Equal(HttpStatusCode.NotFound, archive.StatusCode);
    }

    [Fact]
    public async Task AllRoutesEnforceInventoryPermissions()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var id = Guid.NewGuid();
        foreach (var suffix in new[] { "", "/options", $"/hydrate?ids={id}", "/tree", $"/{id}", $"/{id}/descendants", $"/{id}/affected-parts" })
        {
            using var response = await Request(client, HttpMethod.Get, Groups + suffix, null, apiKey: TestApplication.ReaderKey);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        var body = new CatalogSave("RAW", "Materials");
        using var create = await Request(client, HttpMethod.Post, Groups, body, "create", apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        using var update = await Request(client, HttpMethod.Put, $"{Groups}/{id}", body, apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
    }

    [Fact]
    public void IndividualHandlersOwnGroupRoutes()
    {
        var types = typeof(PartSetupService).Assembly.GetTypes();
        foreach (var name in new[] { "SearchPartGroups", "GetPartGroupOptions", "HydratePartGroups", "GetPartGroup", "GetPartGroupTree", "GetPartGroupDescendants", "GetPartGroupAffectedParts" })
            Assert.Single(types, t => t.FullName == $"{typeof(PartSetupService).Namespace}.Queries.{name}Handler");
        foreach (var name in new[] { "CreatePartGroup", "UpdatePartGroup", "ArchivePartGroup" })
            Assert.Single(types, t => t.FullName == $"{typeof(PartSetupService).Namespace}.Commands.{name}Handler");
        Assert.DoesNotContain(typeof(PartSetupService).GetMethods(), m => m.GetParameters().Any(p => p.Name == "groups" && p.ParameterType == typeof(bool)));
    }

    private static async Task<CatalogDto> Create(HttpClient client, CatalogSave body)
    {
        using var response = await Request(client, HttpMethod.Post, Groups, body, Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var group = (await response.Content.ReadFromJsonAsync<CatalogDto>())!;
        Assert.Equal($"{Groups}/{group.Id}", response.Headers.Location?.ToString());
        Assert.Equal("\"1\"", response.Headers.ETag?.ToString());
        return group;
    }

    private static async Task<T> Get<T>(HttpClient client, string suffix)
    {
        using var response = await Request(client, HttpMethod.Get, Groups + suffix, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task Problem(HttpResponseMessage response, string code, string field)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal(field, problem.GetProperty("field").GetString());
    }
}
