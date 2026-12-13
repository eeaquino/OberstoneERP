using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Entities;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class PartQueryTests
{
    private const string Parts = "/api/v1/inventory/parts";

    [Fact]
    public async Task SearchOrdersAndPagesMatchesAcrossNumberNameAndKeywords()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        var keyword = Part("B", "Bearing");
        keyword.SearchKeywords = "Wheel";
        await Seed(app, Part("WHEEL-1", "Assembly"), keyword, Part("A", "Wheel rim"), Part("C", "Bolt"));

        var first = await Get(client, "?search=%20wHeEl%20&page=0&pageSize=2");
        Assert.Equal(1, first.GetProperty("page").GetInt32());
        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.Equal(["A", "B"], Numbers(first));
        var second = await Get(client, "?search=wheel&page=2&pageSize=2");
        Assert.False(second.GetProperty("hasMore").GetBoolean());
        Assert.Equal(["WHEEL-1"], Numbers(second));
        var filtered = await Get(client, $"?ids={keyword.Id}&pageSize=101");
        Assert.Equal(100, filtered.GetProperty("pageSize").GetInt32());
        Assert.Equal(["B"], Numbers(filtered));
    }

    [Fact]
    public async Task ArchivedPartsHydrateButDeletedAndForeignPartsStayHidden()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        var archived = Part("A", "Archived");
        archived.SetupStatus = PartSetupStatus.Archived;
        var deleted = Part("D", "Deleted");
        deleted.IsDeleted = true;
        var company = Part("C", "Other company");
        company.CompanyId = Guid.NewGuid();
        var tenant = Part("T", "Other tenant");
        tenant.TenantId = Guid.NewGuid();
        await Seed(app, archived, deleted, company, tenant, Part("B", "Draft"));

        Assert.Equal(["B"], Numbers(await Get(client, "")));
        Assert.Equal(["A", "B"], Numbers(await Get(client, "?includeInactive=true")));
        var saved = await Get(client, $"/hydrate?ids={company.Id},{archived.Id},{deleted.Id},{tenant.Id}");
        Assert.Equal(["A"], Numbers(saved));
        using var response = await HttpJourneyTests.Request(client, HttpMethod.Get, $"{Parts}/{archived.Id}", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("\"7\"", response.Headers.ETag?.ToString());
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(JsonElement.DeepEquals(saved.GetProperty("items")[0], detail));
        Assert.Equal("Archived", detail.GetProperty("setupStatus").GetString());
        Assert.False(detail.GetProperty("validation").GetProperty("isReady").GetBoolean());
        Assert.Contains(detail.GetProperty("evidence").EnumerateArray(), e => e.GetProperty("kind").GetString() == "Accounting");
        Assert.True(detail.GetProperty("capabilities").GetProperty("isStocked").GetBoolean());
        foreach (var id in new[] { company.Id, tenant.Id, deleted.Id, Guid.NewGuid() })
        {
            var problem = await Get(client, $"/{id}", HttpStatusCode.NotFound);
            Assert.Equal("PartNotFound", problem.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task ReadPermissionAndIdValidationApplyBeforeReturningParts()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        var id = Guid.NewGuid();
        foreach (var path in new[] { "", $"/hydrate?ids={id}", $"/{id}" })
            await Get(client, path, HttpStatusCode.Forbidden, TestApplication.ReaderKey);

        var tooMany = string.Join(',', Enumerable.Repeat(id, 101));
        foreach (var (path, code) in new[] { ("/hydrate", "Required"), ("/hydrate?ids=bad", "InvalidId"), ($"?ids={tooMany}", "TooManyIds") })
        {
            var problem = await Get(client, path, HttpStatusCode.UnprocessableEntity);
            Assert.Equal(code, problem.GetProperty("code").GetString());
            Assert.Equal("ids", problem.GetProperty("field").GetString());
        }
    }

    [Fact]
    public async Task MetadataLookupsPointToRegisteredOptionsEndpoints()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        var lookups = (await Get(client, "/metadata")).GetProperty("lookups");
        using var response = await HttpJourneyTests.Request(client, HttpMethod.Get, "/openapi/v1.json", null);
        response.EnsureSuccessStatusCode();
        var paths = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paths");

        Assert.All(new[] { "uoms", "sites", "warehouses", "bins", "gl" }, key =>
        {
            var url = lookups.GetProperty(key).GetString()!;
            Assert.True(paths.TryGetProperty(url, out var path) && path.TryGetProperty("get", out _), $"Missing GET {url}");
            Assert.Equal($"/api/v1/{(key == "gl" ? "finance/gl-accounts" : key)}/options", url);
        });
    }

    [Fact]
    public async Task OpenApiIncludesEachPartReadOnce()
    {
        await using var app = new TestApplication();
        using var client = CreateClient(app);
        using var response = await HttpJourneyTests.Request(client, HttpMethod.Get, "/openapi/v1.json", null);
        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        var paths = document.GetProperty("paths");
        foreach (var path in new[] { Parts, Parts + "/hydrate", Parts + "/{id}" })
            Assert.Single(paths.GetProperty(path).EnumerateObject(), operation => operation.Name == "get");
    }

    [Theory]
    [InlineData("SearchPartsHandler")]
    [InlineData("HydratePartsHandler")]
    [InlineData("GetPartHandler")]
    public void UniqueQueryHandlers(string name)
    {
        Assert.Single(typeof(PartSetupService).Assembly.GetTypes(), type => type.Name == name);
    }

    private static HttpClient CreateClient(TestApplication app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<JsonElement> Get(HttpClient client, string suffix, HttpStatusCode status = HttpStatusCode.OK, string? key = null)
    {
        using var response = await HttpJourneyTests.Request(client, HttpMethod.Get, Parts + suffix, null, apiKey: key);
        Assert.Equal(status, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string[] Numbers(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("partNumber").GetString()!).ToArray();

    private static Item Part(string number, string name) => new()
    {
        Id = Guid.NewGuid(), TenantId = TestApplication.TenantId, CompanyId = TestApplication.CompanyId,
        ItemNumber = number, Name = name, BaseUomId = Guid.NewGuid(), Version = 7
    };

    private static async Task Seed(TestApplication app, params Item[] parts)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        foreach (var part in parts)
            part.ItemGroup = new ItemGroup { Id = Guid.NewGuid(), TenantId = part.TenantId, CompanyId = part.CompanyId, Code = part.ItemNumber, Name = part.Name };
        db.AddRange(parts);
        await db.SaveChangesAsync();
    }
}
