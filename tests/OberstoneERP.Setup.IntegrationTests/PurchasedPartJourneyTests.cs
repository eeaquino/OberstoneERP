using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>
/// HTTP-only journey; TestApplication owns the real host, publisher/handlers and memory SQLite.
/// SourceRefs: Finance.Common/Setup/ScopeCatalogService.cs; Inventory.Common/Setup/InventoryCatalogDtos.cs;
/// Inventory.Items/{SetupModels,PolicySetupService,PartSetupService,ReferenceHandlers}.cs;
/// Finance.ChartOfAccounts/{SetupEndpoints,ChartSetupService}.cs;
/// Finance.ItemAccounting/{Endpoints,Resolver,AccountingService}.cs;
/// Inventory.Costing/{SetupModels,Endpoints,CostingService}.cs (all under src/Modules).
/// Setup is not a receipt/journal: balance APIs are explicitly unavailable in chart metadata.
/// No domain-store access, seeding, replacement handlers, receipts or journal requests are used.
/// </summary>
public sealed class PurchasedPartJourneyTests
{
    [Fact]
    public async Task PurchasedStockPartInheritsPostingAccountsActivatesAndRevalidatesExactSourceCost()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var journey = new Journey(client);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var tenant = await journey.Post("/api/v1/tenants", new { code = "PURCHASE", name = "Purchased part journey", timeZoneId = "UTC", locale = "en-US" }, "tenant", HttpStatusCode.Created);
        Assert.Equal(TestApplication.TenantId, Id(tenant));
        var currency = await journey.Post("/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 }, "currency", HttpStatusCode.Created);
        var company = await journey.Post("/api/v1/companies", new { code = "PURCHASECO", name = "Purchase Company", defaultCurrencyId = Id(currency) }, "company", HttpStatusCode.Created);
        Assert.Equal(TestApplication.CompanyId, Id(company));
        var site = await journey.Post("/api/v1/sites", new { code = "MAIN", name = "Main site", siteType = "Warehouse", timeZoneId = "UTC" }, "site", HttpStatusCode.Created);
        var uom = await journey.Post("/api/v1/uoms", new { code = "EA", name = "Each", symbol = "ea", uomClass = "Quantity", decimalPlaces = 0 }, "uom", HttpStatusCode.Created);
        // Warehouse creation validates its own asynchronous site projection.
        await journey.WaitGet("/api/v1/sites/options", x => Items(x).Any(r => Id(r) == Id(site)), "site is selectable");
        var warehouse = await journey.PostWhenReferenceReady("/api/v1/warehouses", new { code = "MAINWH", name = "Main warehouse", siteId = Id(site), warehouseType = "Standard" }, "warehouse");
        var parentGroup = await journey.Post("/api/v1/inventory/item-groups", new { code = "PURCHASED", name = "Purchased parts" }, "parent-group", HttpStatusCode.Created);
        var group = await journey.Post("/api/v1/inventory/item-groups", new { code = "FASTENERS", name = "Fasteners", parentId = Id(parentGroup) }, "child-group", HttpStatusCode.Created);
        var part = await journey.Post("/api/v1/inventory/parts", new
        {
            partNumber = "BUY-BOLT", name = "Purchased stock bolt", itemGroupId = Id(group), baseUomId = Id(uom),
            purchaseUomId = Id(uom), salesUomId = Id(uom), itemType = "Purchased", productType = "Stock",
            serialTracking = "None", lotTracking = "None", revisionControl = "None"
        }, "part", HttpStatusCode.Created);
        var partPath = $"/api/v1/inventory/parts/{Id(part)}";
        Assert.Equal("Draft", P(part, "setupStatus").GetString());
        Assert.False(Ready(P(part, "validation")));

        part = await journey.Get(partPath);
        var partSite = await journey.Post(partPath + "/sites", new { referenceId = Id(site), defaultWarehouseId = Id(warehouse), isStocked = true, isPurchasable = true, isSellable = true }, "part-site", HttpStatusCode.Created, Etag(part));
        part = await journey.Get(partPath); // Child creation advanced the parent, not the child ETag.
        await journey.Post(partPath + "/warehouses", new { referenceId = Id(warehouse), itemSiteId = Id(partSite), isStocked = true }, "part-warehouse", HttpStatusCode.Created, Etag(part));
        part = await journey.Get(partPath);
        var sourceVersion = Version(part);
        await journey.WaitGet(partPath + "/sites/options", x => Items(x).Any(r => Id(r) == Id(partSite) && P(r, "isSelectable").GetBoolean()), "part-site projected prerequisites");
        await journey.WaitGet(partPath + "/warehouses/options", x => Items(x).Any(r => P(r, "isSelectable").GetBoolean()), "part-warehouse projected prerequisites");

        var mappings = new List<object>();
        var accounts = new Dictionary<string, JsonElement>();
        foreach (var spec in new[]
        {
            (Role: "InventoryAsset", Category: "Asset", Side: "Debit"),
            (Role: "CostOfGoodsSold", Category: "Expense", Side: "Debit"),
            (Role: "SalesRevenue", Category: "Revenue", Side: "Credit"),
            (Role: "PurchaseAccrual", Category: "Liability", Side: "Credit"),
            (Role: "PurchasePriceVariance", Category: "Expense", Side: "Debit")
        })
        {
            var type = await journey.Post("/api/v1/finance/account-types", new { code = spec.Role, name = spec.Role + " type", category = spec.Category, normalBalance = spec.Side }, "type-" + spec.Role, HttpStatusCode.Created);
            var account = await journey.Post("/api/v1/finance/gl-accounts", new { code = spec.Role, name = spec.Role + " account", accountTypeId = Id(type), permittedRoles = new[] { spec.Role } }, "account-" + spec.Role, HttpStatusCode.Created);
            var options = await journey.WaitGet($"/api/v1/finance/gl-accounts/options?role={spec.Role}&effectiveDate={date}", x => Items(x).Any(r => Id(r) == Id(account) && P(r, "isEligible").GetBoolean()), "role-filtered account " + spec.Role);
            var selected = Items(options).Single(r => Id(r) == Id(account));
            accounts.Add(spec.Role, selected);
            mappings.Add(Mapping(spec.Role, selected));
        }
        var alternativeAsset = await journey.Post("/api/v1/finance/gl-accounts", new { code = "ALTASSET", name = "Alternate stock asset", accountTypeId = P(accounts["InventoryAsset"], "accountTypeId").GetGuid(), permittedRoles = new[] { "InventoryAsset" } }, "alternative-asset", HttpStatusCode.Created);
        var context = new { partId = Id(part), effectiveDate = date, siteId = Id(site), warehouseId = Id(warehouse), draftOverrides = mappings.ToArray() };
        // Preview exposes the ItemAccounting account projections, not merely chart-owner rows.
        await journey.WaitPost("/api/v1/finance/accounting-resolution/preview", context, "projected-accounts", x =>
        {
            var r = P(x, "resolution");
            return P(r, "partSourceVersion").GetInt64() == sourceVersion
                && !P(r, "issues").EnumerateArray().Any(i => new[] { "groupId", "companyId", "siteId", "warehouseId" }.Contains(P(i, "field").GetString()))
                && mappings.Count == P(r, "roles").EnumerateArray().Count(role => P(role, "isEligible").GetBoolean());
        }, "account and group projections observed");
        var profile = await journey.Post("/api/v1/finance/posting-profiles", new { code = "PURCHASED", name = "Purchased standard-cost posting", mappings }, "profile", HttpStatusCode.Created);
        profile = await journey.Post($"/api/v1/finance/posting-profiles/{Id(profile)}/release", new { }, "release-profile", HttpStatusCode.OK, Etag(profile));
        await journey.Post("/api/v1/finance/accounting-assignments", new { targetKind = "ItemGroup", targetId = Id(parentGroup), profileId = Id(profile), profileVersion = Version(profile), effectiveFrom = date }, "group-assignment", HttpStatusCode.Created);

        var policyValues = new { partId = Id(part), siteId = (Guid?)null, warehouseId = (Guid?)null, mode = "Override", costingMethod = "StandardCosting", currencyId = Id(currency), effectiveFrom = date, effectiveTo = (string?)null, partSourceVersion = sourceVersion };
        await journey.WaitPost("/api/v1/part-costing-policies/validate", policyValues, "validate-policy", Ready, "costing owner prerequisites");
        var policy = await journey.Post("/api/v1/part-costing-policies", new { values = policyValues }, "policy", HttpStatusCode.Created);
        policy = await journey.Post($"/api/v1/part-costing-policies/{Id(policy)}/approve", new { }, "approve-policy", HttpStatusCode.OK, Etag(policy));
        var costValues = new { partId = Id(part), policyId = Id(policy), policyVersion = Version(policy), partSourceVersion = sourceVersion, versionCode = "INITIAL", currencyId = Id(currency), baseUomId = Id(uom), effectiveFrom = date, materialCost = 12.3456m, laborCost = 0m, overheadCost = 0m, subcontractCost = 0m, freightCost = 0.6544m, otherCost = 0m, versionType = "Current" };
        await journey.WaitPost("/api/v1/standard-cost-versions/validate", costValues, "validate-cost", Ready, "exact approved policy validation");
        var cost = await journey.Post("/api/v1/standard-cost-versions", new { values = costValues }, "cost", HttpStatusCode.Created);
        cost = await journey.Post($"/api/v1/standard-cost-versions/{Id(cost)}/approve", new { }, "approve-cost", HttpStatusCode.OK, Etag(cost));
        Assert.Equal(13m, P(cost, "totalCost").GetDecimal());

        var resolutionPath = $"/api/v1/finance/parts/{Id(part)}/accounting-readiness?effectiveDate={date}";
        var inherited = await journey.WaitGet(resolutionPath, Ready, "group inherited accounting readiness");
        AssertRole(inherited, "InventoryAsset", Id(accounts["InventoryAsset"]), "ItemGroup", Id(parentGroup));
        var inheritedTrace = P(Role(inherited, "InventoryAsset"), "trace").EnumerateArray().ToArray();
        // Resolver traces existing assignments only; unassigned child tiers have no trace entry.
        // Prove the owned hierarchy separately, then assert the actual selected parent/profile trace.
        var ownedGroup = await journey.Get($"/api/v1/inventory/item-groups/{Id(group)}");
        Assert.Equal(Id(parentGroup), P(ownedGroup, "parentId").GetGuid());
        Assert.Equal(Id(group), P(part, "itemGroupId").GetGuid());
        Assert.Contains(inheritedTrace, x => P(x, "profileId").ValueKind == JsonValueKind.String && P(x, "profileId").GetGuid() == Id(profile) && P(x, "profileVersion").GetInt64() == Version(profile));

        // Explicit part override wins; remove the assignment through its owner to restore inheritance.
        await journey.WaitPost("/api/v1/finance/accounting-resolution/preview", new { partId = Id(part), effectiveDate = date, draftOverrides = new[] { Mapping("InventoryAsset", alternativeAsset) } }, "alternative-projection", x => P(Role(P(x, "resolution"), "InventoryAsset"), "isEligible").GetBoolean(), "alternate asset projection");
        var assignment = await journey.Post("/api/v1/finance/accounting-assignments", new { targetKind = "Part", targetId = Id(part), effectiveFrom = date, overrides = new[] { Mapping("InventoryAsset", alternativeAsset) } }, "part-override", HttpStatusCode.Created);
        var overridden = await journey.Get(resolutionPath);
        AssertRole(overridden, "InventoryAsset", Id(alternativeAsset), "Part", Id(part));
        await journey.Delete($"/api/v1/finance/accounting-assignments/{Id(assignment)}", Etag(assignment));
        AssertRole(await journey.Get(resolutionPath), "InventoryAsset", Id(accounts["InventoryAsset"]), "ItemGroup", Id(parentGroup));

        var wrongRole = await journey.Post("/api/v1/finance/posting-profiles", new { code = "WRONGROLE", name = "Invalid asset mapping", mappings = new[] { Mapping("InventoryAsset", accounts["SalesRevenue"]) } }, "wrong-role", HttpStatusCode.UnprocessableEntity);
        Assert.Contains("AccountNotEligible", wrongRole.GetRawText());
        var wrongOptions = await journey.Get($"/api/v1/finance/gl-accounts/options?role=InventoryAsset&ids={Id(accounts["SalesRevenue"])}&effectiveDate={date}");
        var wrongOption = Assert.Single(Items(wrongOptions));
        Assert.False(P(wrongOption, "isEligible").GetBoolean());
        Assert.Equal("RoleNotPermitted", P(wrongOption, "ineligibilityReason").GetString());

        var preview = await journey.Post("/api/v1/finance/accounting-resolution/preview", new { partId = Id(part), siteId = Id(site), warehouseId = Id(warehouse), effectiveDate = date, transactionKind = "Receipt", quantity = 2, value = 26m }, "receipt-preview", HttpStatusCode.OK);
        Assert.True(Ready(P(preview, "resolution")), preview.GetRawText());
        Assert.Empty(P(preview, "issues").EnumerateArray());
        var lines = P(preview, "lines").EnumerateArray().ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Contains(lines, x => P(x, "side").GetString() == "Debit" && P(x, "accountId").GetGuid() == Id(accounts["InventoryAsset"]) && P(x, "amount").GetDecimal() == 26m);
        Assert.Contains(lines, x => P(x, "side").GetString() == "Credit" && P(x, "accountId").GetGuid() == Id(accounts["PurchaseAccrual"]) && P(x, "amount").GetDecimal() == 26m);
        var capture = await journey.Post($"/api/v1/finance/parts/{Id(part)}/accounting-readiness/validate", new { effectiveDate = date }, "capture-before-activation", HttpStatusCode.OK);
        Assert.True(Ready(capture), capture.GetRawText());
        Assert.Equal(sourceVersion, P(capture, "partSourceVersion").GetInt64());
        part = await journey.WaitGet(partPath, x => Ready(P(x, "validation")), "exact finance and costing activation evidence");
        Assert.Equal(sourceVersion, Version(part));
        var active = await journey.Post(partPath + "/activate", new { }, "activate", HttpStatusCode.OK, Etag(part));
        Assert.Equal("Active", P(active, "setupStatus").GetString());
        Assert.Equal(sourceVersion + 1, Version(active));
        Assert.False(Ready(P(active, "validation"))); // Draft evidence cannot certify the new version.
        var replay = await journey.Post(partPath + "/activate", new { }, "activate", HttpStatusCode.OK, Etag(part));
        Assert.Equal(active.GetRawText(), replay.GetRawText());

        // Activation is a new PartChanged source version. Wait on Costing's HTTP-observed
        // partReference before revalidation: premature revalidation would publish stale evidence.
        var policyPath = $"/api/v1/part-costing-policies/{Id(policy)}";
        policy = await journey.WaitGet(policyPath, x => P(P(x, "partReference"), "sourceVersion").GetInt64() == Version(active), "costing observes activation source");
        var revalidated = await journey.Post(policyPath + "/revalidate", new { }, "revalidate-after-activation", HttpStatusCode.OK, Etag(policy));
        Assert.True(Ready(P(revalidated, "validation")), revalidated.GetRawText());
        Assert.Equal(Version(policy), Version(revalidated));
        Assert.Equal(Version(active), P(P(revalidated, "partReference"), "sourceVersion").GetInt64());
        var currentResolution = await journey.WaitGet(resolutionPath, x => Ready(x) && P(x, "partSourceVersion").GetInt64() == Version(active), "finance observes exact active costing source");
        AssertRole(currentResolution, "PurchasePriceVariance", Id(accounts["PurchasePriceVariance"]), "ItemGroup", Id(parentGroup));
        capture = await journey.Post($"/api/v1/finance/parts/{Id(part)}/accounting-readiness/validate", new { effectiveDate = date }, "capture-after-activation", HttpStatusCode.OK);
        Assert.True(Ready(capture), capture.GetRawText());
        Assert.Equal(Version(active), P(capture, "partSourceVersion").GetInt64());
        part = await journey.WaitGet(partPath, x => Ready(P(x, "validation")), "active exact-source owner readiness");
        foreach (var kind in new[] { "Accounting", "Costing" })
        {
            var evidence = Assert.Single(P(part, "evidence").EnumerateArray(), x => P(x, "kind").GetString() == kind);
            Assert.True(P(evidence, "isReady").GetBoolean(), part.GetRawText());
            Assert.Equal(Version(active), P(evidence, "partSourceVersion").GetInt64());
        }
        var effective = await journey.Get($"/api/v1/standard-cost-versions/effective?partId={Id(part)}&effectiveDate={date}");
        Assert.True(Ready(P(effective, "validation")), effective.GetRawText());
        Assert.Equal(Id(cost), Id(P(effective, "cost")));
        Assert.Equal(Version(cost), Version(P(effective, "cost"))); // No valuation mutation.
        Assert.Equal(sourceVersion, P(P(P(effective, "cost"), "values"), "partSourceVersion").GetInt64());
        Assert.Equal(Version(active), P(P(P(effective, "policy"), "partReference"), "sourceVersion").GetInt64());
        Assert.Equal(13m, P(P(effective, "cost"), "totalCost").GetDecimal());
        await journey.WaitGet($"/api/v1/inventory/parts/options?ids={Id(part)}", x => Items(x).Any(r => Id(r) == Id(part) && P(r, "isSelectable").GetBoolean()), "active selectable purchased part");
        foreach (var account in accounts.Values)
            Assert.Equal(Version(account), Version(await journey.Get($"/api/v1/finance/gl-accounts/{Id(account)}")));
        var metadata = await journey.Get("/api/v1/finance/gl-accounts/metadata");
        Assert.False(P(metadata, "balancesExposed").GetBoolean());
        // The owners expose no balances: do not fabricate a zero-balance assertion or read tables.
    }

    private static JsonElement P(JsonElement value, string name) => value.EnumerateObject().Single(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    private static Guid Id(JsonElement value) => P(value, "id").GetGuid();
    private static long Version(JsonElement value) => P(value, "version").GetInt64();
    private static string Etag(JsonElement value) => "\"" + Version(value) + "\"";
    private static bool Ready(JsonElement value) => P(value, "isReady").GetBoolean();
    private static JsonElement[] Items(JsonElement value) => P(value, "items").EnumerateArray().ToArray();
    private static object Mapping(string role, JsonElement account) => new { role, mode = "Override", accountId = Id(account), requiredAccountVersion = Version(account) };
    private static JsonElement Role(JsonElement resolution, string role) => P(resolution, "roles").EnumerateArray().Single(x => P(x, "role").GetString() == role);
    private static void AssertRole(JsonElement resolution, string role, Guid account, string kind, Guid source)
    {
        var result = Role(resolution, role);
        Assert.Equal(account, P(result, "accountId").GetGuid());
        Assert.True(P(result, "isEligible").GetBoolean(), resolution.GetRawText());
        Assert.Contains(P(result, "trace").EnumerateArray(), x => P(x, "kind").GetString() == kind && Id(x) == source && P(x, "mode").GetString() == "Override");
    }

    internal sealed class Journey(HttpClient client)
    {
        private readonly string prefix = "purchased-" + Guid.NewGuid().ToString("N") + "-";
        public Task<JsonElement> Get(string path) => Send(HttpMethod.Get, path, null, null, HttpStatusCode.OK);
        public Task<JsonElement> Post(string path, object body, string operation, HttpStatusCode status, string? etag = null) => Send(HttpMethod.Post, path, body, prefix + operation, status, etag);
        public Task<JsonElement> Delete(string path, string etag) => Send(HttpMethod.Delete, path, null, null, HttpStatusCode.OK, etag);
        private async Task<JsonElement> Send(HttpMethod method, string path, object? body, string? key, HttpStatusCode expected, string? etag = null)
        {
            using var response = await HttpJourneyTests.Request(client, method, path, body, key, etag);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{method} {path}: expected {(int)expected}, got {(int)response.StatusCode}. Exact response body:\n{text}");
            using var json = JsonDocument.Parse(text);
            var result = json.RootElement.Clone();
            if (expected is HttpStatusCode.Created || (etag is not null && method != HttpMethod.Delete && !path.EndsWith("/revalidate", StringComparison.Ordinal)))
                Assert.Equal(Etag(result), response.Headers.ETag?.Tag);
            return result;
        }
        public Task<JsonElement> WaitGet(string path, Func<JsonElement, bool> condition, string because) => Wait(() => Get(path), condition, because);
        public Task<JsonElement> WaitPost(string path, object body, string operation, Func<JsonElement, bool> condition, string because)
        {
            var attempt = 0;
            return Wait(() => Post(path, body, operation + "-observation-" + ++attempt, HttpStatusCode.OK), condition, because);
        }
        // This create endpoint has no projected-site lookup of its own. Retry only its explicit
        // reference-not-ready rejection; every failed/successful attempt has a distinct stable key.
        public async Task<JsonElement> PostWhenReferenceReady(string path, object body, string operation)
        {
            var clock = Stopwatch.StartNew();
            var attempt = 0;
            string text;
            do
            {
                using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path, body, prefix + operation + "-attempt-" + ++attempt);
                text = await response.Content.ReadAsStringAsync();
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    using var json = JsonDocument.Parse(text);
                    var result = json.RootElement.Clone();
                    Assert.Equal(Etag(result), response.Headers.ETag?.Tag);
                    return result;
                }
                Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity && text.Contains("ReferenceNotReady", StringComparison.Ordinal), $"POST {path}: {(int)response.StatusCode}. Exact response body:\n{text}");
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(TimeSpan.FromMilliseconds(100));
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Projected reference did not become ready within 30s: POST {path}. Exact response body:\n{text}");
            throw new InvalidOperationException("Unreachable after assertion failure.");
        }
        private static async Task<JsonElement> Wait(Func<Task<JsonElement>> observe, Func<JsonElement, bool> condition, string because)
        {
            var clock = Stopwatch.StartNew();
            JsonElement last = default;
            do
            {
                last = await observe();
                if (condition(last)) return last;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(TimeSpan.FromMilliseconds(100)); // Only inside the bounded condition wait.
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Condition not satisfied within 30s: {because}. Exact last response body:\n{last.GetRawText()}");
            return last;
        }
    }
}
