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
using OberstoneERP.Setup;
using Xunit;
using static OberstoneERP.Tests.HttpJourneyTests;

namespace OberstoneERP.Tests;

public sealed class PartRevisionTests
{
    private static readonly WebApplicationFactoryClientOptions Options = new() { BaseAddress = new Uri("https://localhost") };
    private static readonly DateOnly Start = new(2030, 1, 1);
    private static readonly RevisionSave Draft = new(" a ", " spec ", Start, Start.AddMonths(1), Notes: " note ");
    private static string PathFor(Guid id) => $"/api/v1/inventory/parts/{id}/revisions";

    [Fact]
    public void ConcreteHandlersOwnAllRevisionRoutes()
    {
        var service = typeof(PartSetupService);
        var types = service.Assembly.GetTypes();
        foreach (var name in new[] { "SearchPartRevisions", "HydratePartRevisions", "GetPartRevisionOptions", "GetPartRevision",
                     "GetEffectivePartRevision", "GetPartRevisionHistory", "GetPartRevisionDifferences" })
            Assert.Contains(types, t => t.FullName == $"{service.Namespace}.Queries.{name}Handler" && typeof(FastEndpoints.IEndpoint).IsAssignableFrom(t) && !t.IsAbstract);
        foreach (var verb in new[] { "Create", "Update", "Delete", "Clone", "Submit", "Approve", "Reject", "ReturnToDraft", "Release", "Obsolete" })
            Assert.Contains(types, t => t.FullName == $"{service.Namespace}.Commands.{verb}PartRevisionHandler" && typeof(FastEndpoints.IEndpoint).IsAssignableFrom(t) && !t.IsAbstract);
        Assert.DoesNotContain(service.GetMethods(), m => m.Name is "RevisionSave" or "RevisionDelete" or "RevisionAction" or "RevisionGet"
            or "RevisionList" or "HydrateRevisions" or "RevisionOptions" or "EffectiveRevision" or "RevisionHistory" or "RevisionDifferences");
    }

    [Fact]
    public async Task OpenApiPreservesAllRevisionOperations()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var paths = (await Get<JsonElement>(client, "/openapi/v1.json")).GetProperty("paths");
        const string root = "/api/v1/inventory/parts/{partId}/revisions";
        var operations = paths.EnumerateObject().Where(x => x.Name.StartsWith(root, StringComparison.Ordinal))
            .SelectMany(path => path.Value.EnumerateObject().Where(x => x.Name is "get" or "post" or "put" or "delete" or "patch")
                .Select(operation => operation.Name + path.Name[root.Length..]));
        string[] expected = ["get", "get/{id}", "get/hydrate", "get/options", "get/effective", "get/{id}/history", "get/differences",
            "post", "put/{id}", "delete/{id}", "post/{id}/clone", "post/{id}/submit", "post/{id}/approve", "post/{id}/reject",
            "post/{id}/return-to-draft", "post/{id}/release", "post/{id}/obsolete"];
        Assert.Equal(expected.Order(), operations.Order());
    }

    [Fact]
    public async Task FailurePublishingParentRollsBackBothSnapshotsAuditVersionsAndReceipt()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app);
        var draft = await Write(client, path, Draft, 7);
        var submit = $"{path}/{draft.Id}/submit";
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailParent AFTER INSERT ON __Erp_OutboxMessages
            WHEN NEW.TypeName LIKE '%PartChangedV1%'
            BEGIN SELECT RAISE(ABORT, 'Test rejected parent'); END;
            """);
        using var failure = await Request(client, HttpMethod.Post, submit, new ActionSave(), "rollback", "\"1\"");
        Assert.Equal(HttpStatusCode.Conflict, failure.StatusCode);
        Assert.Equal(8, (await db.Set<Item>().AsNoTracking().SingleAsync()).Version);
        var saved = await db.Set<ItemRevision>().AsNoTracking().SingleAsync();
        Assert.Equal((1L, RevisionStatus.Draft), (saved.Version, saved.Status));
        Assert.False(await db.Set<RevisionTransition>().AnyAsync());
        Assert.Equal(1, await db.Set<SetupRequestReceipt>().CountAsync());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM __Erp_OutboxMessages").SingleAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailParent");
        var retry = await Write(client, submit, new ActionSave(), 1, key: "rollback");
        Assert.Equal("InReview", retry.Status);
        Assert.Equal(retry, await Write(client, submit, new ActionSave(), 1, key: "rollback"));
        Assert.Equal(1, await db.Set<RevisionTransition>().CountAsync());
        Assert.Equal(4, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM __Erp_OutboxMessages").SingleAsync());
    }

    [Fact]
    public async Task ParentVersionForCreateRevisionVersionForEditsAndOneEventPairPerMutation()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app);
        await Error(client, HttpMethod.Post, path, Draft, null, 428);
        await Error(client, HttpMethod.Post, path, Draft, 1, 412);
        await Error(client, HttpMethod.Post, path, Draft with { EffectiveTo = Start }, 7, 422, "InvalidInterval", "effectiveTo");
        var revision = await Write(client, path, Draft, 7, key: "create");
        Assert.Equal(revision, await Write(client, path, Draft, 7, key: "create"));
        Assert.Equal(("A", "spec", "note", "Draft", 1L), (revision.RevisionCode, revision.Specification, revision.Notes, revision.Status, revision.Version));
        var detail = $"{path}/{revision.Id}";
        await Error(client, HttpMethod.Put, detail, Draft, 8, 412);
        var edited = await Write(client, detail, Draft with { Specification = "Updated" }, 1, HttpMethod.Put);
        Assert.Equal(2, edited.Version);
        using var get = await Request(client, HttpMethod.Get, detail, null);
        Assert.Equal("\"2\"", get.Headers.ETag?.ToString());
        Assert.Equal(edited, await get.Content.ReadFromJsonAsync<RevisionDto>());
        await Error(client, HttpMethod.Delete, detail, new ActionSave(), 2, 422, "InvalidLength", "reason");
        await Write(client, detail, new ActionSave("Retired"), 2, HttpMethod.Delete);
        await Error(client, HttpMethod.Get, detail, null, null, 404, "RevisionNotFound");
        await Error(client, HttpMethod.Post, path, Draft, 10, 409);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var serializer = scope.ServiceProvider.GetRequiredService<IEventSerializer>();
        var bytes = await db.Database.SqlQueryRaw<byte[]>("SELECT Payload AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%RevisionReferenceChangedV1%'").ToListAsync();
        var events = bytes.Select(b => serializer.DeserializePayload<RevisionReferenceChangedV1>(b)!).OrderBy(e => e.Version).ToArray();
        Assert.Equal(new long[] { 1, 2, 3 }, events.Select(e => e.Version));
        Assert.Equal(new long[] { 8, 9, 10 }, events.Select(e => e.PartVersion));
        Assert.Equal(new[] { true, true, false }, events.Select(e => e.IsActive));
        var snapshots = await db.Database.SqlQueryRaw<byte[]>("SELECT Payload AS Value FROM __Erp_OutboxMessages WHERE TypeName LIKE '%PartChangedV1%'").ToListAsync();
        Assert.Equal(new long[] { 8, 9, 10 }, snapshots.Select(b => serializer.DeserializePayload<PartChangedV1>(b)!.Version).Order());
    }

    [Fact]
    public async Task ReviewRequiresReasonsRecordsHistoryAndClearsApprovalOnReturn()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app);
        var draft = await Write(client, path, Draft, 7);
        var detail = $"{path}/{draft.Id}";
        await Error(client, HttpMethod.Post, detail + "/release", new ActionSave(), 1, 409, "InvalidTransition");
        await Write(client, detail + "/submit", new ActionSave(), 1);
        await Error(client, HttpMethod.Post, detail + "/reject", new ActionSave(), 2, 422, "InvalidLength", "reason");
        var rejected = await Write(client, detail + "/reject", new ActionSave("Wrong size"), 2);
        Assert.Equal("Rejected", rejected.Status);
        await Write(client, detail + "/return-to-draft", new ActionSave("Correct"), 3);
        await Write(client, detail + "/submit", new ActionSave(), 4);
        var approved = await Write(client, detail + "/approve", new ActionSave(), 5);
        Assert.Equal(TestApplication.UserId, approved.ApprovedBy);
        Assert.NotNull(approved.ApprovedAt);
        var returned = await Write(client, detail + "/return-to-draft", new ActionSave("Rework"), 6);
        Assert.Null(returned.ApprovedBy);
        Assert.Null(returned.ApprovedAt);
        var history = await Get<PageResult<RevisionHistoryDto>>(client, detail + "/history?pageSize=2");
        Assert.True(history.HasMore);
        Assert.Equal(new[] { "InReview", "Rejected" }, history.Items.Select(x => x.ToStatus));
        Assert.Equal("Wrong size", history.Items[1].Reason);
        Assert.All(history.Items, row => Assert.Equal(TestApplication.UserId, row.ActorId));
    }

    [Fact]
    public async Task ReleaseIsImmutableCloneKeepsSourceAndDefaultsUseExclusiveEnd()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app);
        var draft = await Write(client, path, Draft, 7);
        var detail = $"{path}/{draft.Id}";
        await Write(client, detail + "/submit", new ActionSave(), 1);
        await Write(client, detail + "/approve", new ActionSave(), 2);
        var release = await Write(client, detail + "/release", new ActionSave(), 3);
        Assert.Equal("Released", release.Status);
        Assert.NotNull(release.ReleasedAt);
        Assert.Equal(release.Id, (await Get<RevisionDto>(client, path + "/effective?date=2030-01-01")).Id);
        using var end = await Request(client, HttpMethod.Get, path + "/effective?date=2030-02-01", null);
        Assert.Equal(HttpStatusCode.OK, end.StatusCode);
        Assert.Empty(await end.Content.ReadAsStringAsync());
        await Error(client, HttpMethod.Put, detail, Draft, 4, 422, "ImmutableRevision", "status");
        await Error(client, HttpMethod.Delete, detail, new ActionSave("Remove"), 4, 409, "ImmutableRevision");
        var copy = await Write(client, detail + "/clone", new ActionSave(Code: "B"), 4);
        Assert.Equal(release.Id, copy.ClonedFromRevisionId);
        Assert.Equal("Draft", copy.Status);
        Assert.Null(copy.ApprovedBy);
        Assert.Null(copy.ReleasedAt);
        Assert.Equal(1, copy.Version);
        var differences = $"{path}/differences?leftId={draft.Id}&rightId={copy.Id}";
        Assert.Empty(await Get<RevisionDifferenceDto[]>(client, differences));
        var other = $"{path}/{copy.Id}";
        await Write(client, other, Draft with { RevisionCode = "B", Specification = "Updated", Notes = "New", EffectiveTo = null }, 1, HttpMethod.Put);
        Assert.Equal(new[] { "specification", "notes", "effectiveTo" }, (await Get<RevisionDifferenceDto[]>(client, differences)).Select(x => x.Field));
        var page = await Get<PageResult<RevisionDto>>(client, path + "?pageSize=1");
        Assert.True(page.HasMore);
        Assert.Equal(release.Id, Assert.Single(page.Items).Id);
        var options = await Get<PageResult<OptionDto>>(client, path + "/options");
        Assert.True(options.Items[0].IsSelectable);
        Assert.Equal("Revision is not released.", options.Items[1].Reason);
        await Write(client, other + "/submit", new ActionSave(), 2);
        await Write(client, other + "/approve", new ActionSave(), 3);
        await Error(client, HttpMethod.Post, other + "/release", new ActionSave(), 4, 422, "OverlappingDefaultRevision", "effectiveFrom");
        await Write(client, detail + "/obsolete", new ActionSave("Replaced"), 4);
        var historical = await Get<PageResult<RevisionDto>>(client, $"{path}/hydrate?ids={draft.Id}");
        Assert.Equal("Obsolete", Assert.Single(historical.Items).Status);
        await Write(client, other + "/release", new ActionSave(), 4);
    }

    [Fact]
    public async Task ParentScopeAndPermissionsCoverReadsAndWrites()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(Options);
        var path = await Seed(app);
        var revision = await Write(client, path, Draft, 7);
        var foreign = await Seed(app, Guid.NewGuid());
        await Error(client, HttpMethod.Get, foreign, null, null, 404, "PartNotFound");
        await Error(client, HttpMethod.Post, foreign, Draft, 7, 404, "PartNotFound");
        await Error(client, HttpMethod.Get, path + "/hydrate", null, null, 422, "Required", "ids");
        await Error(client, HttpMethod.Get, path + "/hydrate?ids=bad", null, null, 422, "InvalidId", "ids");
        var detail = $"/{revision.Id}";
        foreach (var suffix in new[] { "", detail, "/options", $"/hydrate?ids={revision.Id}", "/effective", detail + "/history", "/differences" })
            await Denied(HttpMethod.Get, path + suffix, null);
        await Denied(HttpMethod.Post, path, Draft);
        await Denied(HttpMethod.Put, path + detail, Draft);
        await Denied(HttpMethod.Delete, path + detail, new ActionSave("Delete"));
        foreach (var action in new[] { "submit", "approve", "reject", "return-to-draft", "release", "obsolete", "clone" })
            await Denied(HttpMethod.Post, $"{path}{detail}/{action}", new ActionSave());

        async Task Denied(HttpMethod method, string url, object? body)
        {
            using var response = await Request(client, method, url, body, Guid.NewGuid().ToString(), "\"1\"", TestApplication.ReaderKey);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    private static async Task<string> Seed(TestApplication app, Guid? companyId = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OberstoneDbContext>();
        var company = companyId ?? TestApplication.CompanyId;
        var tenant = TestApplication.TenantId;
        var part = new Item
        {
            Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, ItemNumber = "P-1", Name = "Part", Version = 7,
            ItemType = ItemType.Purchased, BaseUomId = Guid.NewGuid(),
            ItemGroup = new ItemGroup { Id = Guid.NewGuid(), CompanyId = company, TenantId = tenant, Code = "G", Name = "Group", IsActive = true }
        };
        db.AddRange(part,
            new ItemReference { Id = company, TenantId = tenant, CompanyId = company, Kind = "Company", IsActive = true, SourceVersion = 1 },
            new ItemReference { Id = part.BaseUomId, TenantId = tenant, CompanyId = Guid.Empty, Kind = "Uom", IsActive = true, SourceVersion = 1 });
        await db.SaveChangesAsync();
        return PathFor(part.Id);
    }

    private static async Task<T> Get<T>(HttpClient client, string path)
    {
        using var response = await Request(client, HttpMethod.Get, path, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<RevisionDto> Write(HttpClient client, string path, object body, long version, HttpMethod? method = null, string? key = null)
    {
        using var response = await Request(client, method ?? HttpMethod.Post, path, body, key ?? Guid.NewGuid().ToString(), $"\"{version}\"");
        var created = path.EndsWith("/revisions") || path.EndsWith("/clone");
        Assert.Equal(created ? HttpStatusCode.Created : HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<RevisionDto>())!;
        Assert.Equal($"\"{result.Version}\"", response.Headers.ETag?.ToString());
        if (created) Assert.Equal($"{PathFor(result.PartId)}/{result.Id}", response.Headers.Location?.ToString());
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
