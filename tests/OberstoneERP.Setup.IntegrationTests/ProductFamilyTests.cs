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
using OberstoneERP.Setup;
using Xunit;
using static OberstoneERP.Tests.HttpJourneyTests;

namespace OberstoneERP.Tests;

public sealed class ProductFamilyTests
{
    private const string Families = "/api/v1/inventory/product-families";
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public async Task PutChecksVersionBeforeRequiringDedicatedArchive()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var family = await Create(client, new("RAW", "Materials"));
        var path = $"{Families}/{family.Id}";
        var body = new CatalogSave("RAW", "Edited", IsActive: false);
        using var missing = await Request(client, HttpMethod.Put, path, body);
        Assert.Equal((HttpStatusCode)428, missing.StatusCode);
        using var stale = await Request(client, HttpMethod.Put, path, body, ifMatch: "\"2\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var bypass = await Request(client, HttpMethod.Put, path, body, ifMatch: "\"1\"");
        await Problem(bypass, "ArchiveRequired", "isActive");
        Assert.Equal(family, await Get<CatalogDto>(client, $"/{family.Id}"));
    }

    [Fact]
    public async Task ArchiveRequiresPermissionReasonAndVersionAndReplaysOnce()
    {
        await using var app = new TestApplication();
        await using var host = app.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:DevelopmentIdentities:1:Permissions:0"] = "Inventory.Items.Families.Edit"
            })));
        using var client = host.CreateClient(Options);
        var family = await Create(client, new(" raw ", " Materials ", " Desc "));
        Assert.Equal("RAW", family.Code);
        Assert.Equal("Materials", family.Name);
        Assert.Equal("Desc", family.Description);
        var path = $"{Families}/{family.Id}/archive";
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

        using var edit = await Request(client, HttpMethod.Put, $"{Families}/{family.Id}", new CatalogSave("RAW", "Restored"),
            ifMatch: "\"2\"", apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal("\"3\"", edit.Headers.ETag?.ToString());
        using var detail = await Request(client, HttpMethod.Get, $"{Families}/{family.Id}", null);
        Assert.Equal("\"3\"", detail.Headers.ETag?.ToString());
        Assert.True((await detail.Content.ReadFromJsonAsync<CatalogDto>())!.IsActive);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var serializer = scope.ServiceProvider.GetRequiredService<IEventSerializer>();
        var payloads = await db.Database.SqlQueryRaw<byte[]>(
            "SELECT Payload AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%ProductFamilyChangedV1%'").ToListAsync();
        var events = payloads.Select(x => serializer.DeserializePayload<ProductFamilyChangedV1>(x)!).OrderBy(x => x.Version).ToArray();
        Assert.Equal(new long[] { 1, 2, 3 }, events.Select(x => x.Version));
        Assert.Equal(new[] { true, false, true }, events.Select(x => x.IsActive));
        Assert.All(events, x =>
        {
            Assert.Equal(family.Id, x.Id);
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
        using var missing = await Request(client, HttpMethod.Get, Families + "/hydrate", null);
        await Problem(missing, "Required", "ids");
        using var excessive = await Request(client, HttpMethod.Get, Families + "/hydrate?ids=" + string.Join(',', Enumerable.Repeat(first.Id, 101)), null);
        await Problem(excessive, "TooManyIds", "ids");
        using var duplicate = await Request(client, HttpMethod.Post, Families, new CatalogSave(" c ", "Reserved"), "duplicate");
        await Problem(duplicate, "DuplicateFamilyCode", "code");
    }

    [Fact]
    public async Task CreateReplaysAndParentsAreNeverSupported()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var body = new CatalogSave("RAW", "Materials");
        using var created = await Request(client, HttpMethod.Post, Families, body, "create");
        using var replay = await Request(client, HttpMethod.Post, Families, body, "create");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        var family = (await created.Content.ReadFromJsonAsync<CatalogDto>())!;
        Assert.Null(family.ParentId);
        Assert.Equal(family, await replay.Content.ReadFromJsonAsync<CatalogDto>());
        var invalid = new CatalogSave("CHILD", "Child", ParentId: family.Id);
        using var create = await Request(client, HttpMethod.Post, Families, invalid, "invalid");
        await Problem(create, "NotSupported", "parentId");
        using var edit = await Request(client, HttpMethod.Put, $"{Families}/{family.Id}", invalid, ifMatch: "\"1\"");
        await Problem(edit, "NotSupported", "parentId");
        Assert.Equal(family, Assert.Single((await Get<PageResult<CatalogDto>>(client, "")).Items));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForeignScopeIsHiddenAndCannotBeChanged(bool otherTenant)
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var foreign = new ProductFamily
        {
            Id = Guid.NewGuid(), Code = "FOREIGN", Name = "Foreign", Version = 1,
            TenantId = otherTenant ? Guid.NewGuid() : TestApplication.TenantId,
            CompanyId = otherTenant ? TestApplication.CompanyId : Guid.NewGuid()
        };
        db.Add(foreign);
        await db.SaveChangesAsync();
        var id = foreign.Id;
        Assert.Empty((await Get<PageResult<CatalogDto>>(client, $"/hydrate?ids={id}")).Items);
        using var detail = await Request(client, HttpMethod.Get, $"{Families}/{id}", null);
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        using var edit = await Request(client, HttpMethod.Put, $"{Families}/{id}", new CatalogSave("NEW", "New"), ifMatch: "\"1\"");
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        using var archive = await Request(client, HttpMethod.Post, $"{Families}/{id}/archive", new ActionSave("Old"), "archive", "\"1\"");
        Assert.Equal(HttpStatusCode.NotFound, archive.StatusCode);
    }

    [Fact]
    public async Task AllRoutesEnforceInventoryPermissions()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var id = Guid.NewGuid();
        foreach (var suffix in new[] { "", "/options", $"/hydrate?ids={id}", $"/{id}" })
        {
            using var response = await Request(client, HttpMethod.Get, Families + suffix, null, apiKey: TestApplication.ReaderKey);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        var body = new CatalogSave("RAW", "Materials");
        using var create = await Request(client, HttpMethod.Post, Families, body, "create", apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        using var update = await Request(client, HttpMethod.Put, $"{Families}/{id}", body, apiKey: TestApplication.ReaderKey);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
    }

    [Fact]
    public void IndividualHandlersOwnFamilyRoutes()
    {
        var types = typeof(PartSetupService).Assembly.GetTypes();
        foreach (var name in new[] { "SearchProductFamilies", "GetProductFamilyOptions", "HydrateProductFamilies", "GetProductFamily" })
            Assert.Single(types, t => t.FullName == $"{typeof(PartSetupService).Namespace}.Queries.{name}Handler");
        foreach (var name in new[] { "CreateProductFamily", "UpdateProductFamily", "ArchiveProductFamily" })
            Assert.Single(types, t => t.FullName == $"{typeof(PartSetupService).Namespace}.Commands.{name}Handler");
        Assert.DoesNotContain(typeof(PartSetupService).GetMethods(), m => m.Name is "CatalogList" or "CatalogOptions" or "HydrateCatalog" or "CatalogGet" or "CatalogSave" or "CatalogArchive");
    }

    private static async Task<CatalogDto> Create(HttpClient client, CatalogSave body)
    {
        using var response = await Request(client, HttpMethod.Post, Families, body, Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var family = (await response.Content.ReadFromJsonAsync<CatalogDto>())!;
        Assert.Equal($"{Families}/{family.Id}", response.Headers.Location?.ToString());
        Assert.Equal("\"1\"", response.Headers.ETag?.ToString());
        return family;
    }

    private static async Task<T> Get<T>(HttpClient client, string suffix)
    {
        using var response = await Request(client, HttpMethod.Get, Families + suffix, null);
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
