using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>
/// Real HTTP, trusted development identities and real owner outbox/projections in TestApplication's
/// named-memory database. SourceRefs: Finance.ItemAccounting/{Endpoints,AdjustmentPolicyEndpoints,
/// AdjustmentPolicyService,TransactionPreviewService,TransactionResolver,AccountingService}.cs;
/// Inventory.Costing/{AdjustmentTypeCatalog,AdjustmentTypeEndpoints,CostingService}.cs;
/// Finance.ChartOfAccounts/SetupEndpoints.cs; Inventory.Items/PartSetupService.cs.
/// These are pure account illustrations, not executed adjustments, stock movements or journals.
/// </summary>
public sealed class AccountingTransactionJourneyTests
{
    private const string PreviewPath = "/api/v1/finance/accounting-resolution/preview";

    [Fact]
    public async Task AuthoredTypePoliciesSignedAdjustmentsAndIndependentWarehouseTransfersHaveExactOwnerProvenance()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var j = new Journey(client);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var tenant = await j.Create("/api/v1/tenants", new { code = "TRANSACTIONS", name = "Accounting transaction journey", timeZoneId = "UTC", locale = "en-US" });
        Assert.Equal(TestApplication.TenantId, Id(tenant));
        var usd = await j.Create("/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 });
        var eur = await j.Create("/api/v1/currencies", new { code = "EUR", name = "Euro", symbol = "EUR", decimalPlaces = 2 });
        var company = await j.Create("/api/v1/companies", new { code = "TRANSACTIONCO", name = "Transaction Company", defaultCurrencyId = Id(usd) });
        Assert.Equal(TestApplication.CompanyId, Id(company));
        var uom = await j.Create("/api/v1/uoms", new { code = "EA", name = "Each", symbol = "ea", uomClass = "Quantity", decimalPlaces = 0 });
        var group = await j.Create("/api/v1/inventory/item-groups", new { code = "PURCHASED", name = "Purchased stock" });
        var sites = new List<JsonElement>();
        var warehouses = new List<JsonElement>();
        foreach (var code in new[] { "SOURCE", "DESTINATION" })
        {
            var site = await j.Create("/api/v1/sites", new { code, name = code + " site", siteType = "Warehouse", timeZoneId = "UTC" });
            sites.Add(site);
            await j.WaitGet("/api/v1/sites/options", x => Items(x).Any(r => Id(r) == Id(site)), code + " site option");
            warehouses.Add(await j.CreateWhenReady("/api/v1/warehouses", new { code = code + "WH", name = code + " warehouse", siteId = Id(site), warehouseType = "Standard" }));
        }
        var part = await j.Create("/api/v1/inventory/parts", new
        {
            partNumber = "TRANSFER-BOLT", name = "Purchased FIFO stock bolt", itemGroupId = Id(group), baseUomId = Id(uom),
            purchaseUomId = Id(uom), salesUomId = Id(uom), itemType = "Purchased", productType = "Stock",
            serialTracking = "None", lotTracking = "None", revisionControl = "None"
        });
        var partPath = $"/api/v1/inventory/parts/{Id(part)}";
        for (var n = 0; n < 2; n++)
        {
            part = await j.Get(partPath);
            var partSite = await j.Create(partPath + "/sites", new { referenceId = Id(sites[n]), defaultWarehouseId = Id(warehouses[n]), isStocked = true, isPurchasable = true, isSellable = true }, Etag(part));
            part = await j.Get(partPath);
            var partWarehouse = await j.Create(partPath + "/warehouses", new { referenceId = Id(warehouses[n]), itemSiteId = Id(partSite), isStocked = true }, Etag(part));
            await j.WaitGet(partPath + "/sites/options", x => Items(x).Any(r => Id(r) == Id(partSite) && B(r, "isSelectable")), "eligible part-site");
            await j.WaitGet(partPath + "/warehouses/options", x => Items(x).Any(r => Id(r) == Id(partWarehouse) && B(r, "isSelectable")), "eligible part-warehouse");
        }
        part = await j.Get(partPath);
        var sourceVersion = Version(part);
        Assert.Equal("Draft", P(part, "setupStatus").GetString());

        var accounts = new Dictionary<string, JsonElement>();
        foreach (var spec in new[]
        {
            ("InventoryAsset", "Asset", "Debit"), ("CostOfGoodsSold", "Expense", "Debit"),
            ("PurchaseAccrual", "Liability", "Credit"), ("SalesRevenue", "Revenue", "Credit"),
            ("InventoryAdjustmentGain", "Revenue", "Credit"), ("InventoryAdjustmentLoss", "Expense", "Debit"),
            ("InventoryInTransit", "Asset", "Debit")
        })
        {
            var type = await j.Create("/api/v1/finance/account-types", new { code = spec.Item1, name = spec.Item1, category = spec.Item2, normalBalance = spec.Item3 });
            var account = await j.Create("/api/v1/finance/gl-accounts", new { code = spec.Item1, name = spec.Item1, accountTypeId = Id(type), permittedRoles = new[] { spec.Item1 } });
            var options = await j.WaitGet($"/api/v1/finance/gl-accounts/options?role={spec.Item1}&effectiveDate={date}", x => Items(x).Any(r => Id(r) == Id(account) && B(r, "isEligible")), "chart role option " + spec.Item1);
            accounts.Add(spec.Item1, Items(options).Single(r => Id(r) == Id(account)));
        }
        async Task<JsonElement> ExtraAccount(string code, string role, Guid? currencyId = null, bool isActive = true)
        {
            return await j.Create("/api/v1/finance/gl-accounts", new { code, name = code, accountTypeId = P(accounts[role], "accountTypeId").GetGuid(), currencyId, isActive, permittedRoles = new[] { role } });
        }
        var destinationAsset = await ExtraAccount("DESTASSET", "InventoryAsset");
        var overrideGain = await ExtraAccount("OVERRIDEGAIN", "InventoryAdjustmentGain");
        var inactiveGain = await ExtraAccount("INACTIVEGAIN", "InventoryAdjustmentGain", isActive: false);
        var foreignGain = await j.CreateWhenReady("/api/v1/finance/gl-accounts", new { code = "EURGAIN", name = "Euro gain", accountTypeId = P(accounts["InventoryAdjustmentGain"], "accountTypeId").GetGuid(), currencyId = Id(eur), permittedRoles = new[] { "InventoryAdjustmentGain" } });

        var policyValues = new { partId = Id(part), mode = "Override", costingMethod = "FIFO", currencyId = Id(usd), effectiveFrom = date, partSourceVersion = sourceVersion };
        await j.WaitPost("/api/v1/part-costing-policies/validate", policyValues, Ready, "costing exact part and company prerequisites");
        var costPolicy = await j.Create("/api/v1/part-costing-policies", new { values = policyValues });
        costPolicy = await j.Post($"/api/v1/part-costing-policies/{Id(costPolicy)}/approve", new { }, HttpStatusCode.OK, Etag(costPolicy));
        var baseMappings = accounts.Where(x => x.Key != "InventoryInTransit").Select(x => Mapping(x.Key, x.Value)).ToArray();
        await j.WaitPost(PreviewPath, new { partId = Id(part), effectiveDate = date, siteId = Id(sites[0]), warehouseId = Id(warehouses[0]), draftOverrides = baseMappings }, x => Ready(x) && P(P(x, "resolution"), "partSourceVersion").GetInt64() == sourceVersion, "finance FIFO/current-part and account projections");
        async Task<JsonElement> ReleaseProfile(string code, object[] mappings)
        {
            // Use the read-only preview as the observable local-account projection barrier.
            var selectedMappings = JsonSerializer.SerializeToElement(mappings).EnumerateArray().ToArray();
            await j.WaitPost(PreviewPath, new { partId = Id(part), effectiveDate = date, draftOverrides = mappings }, x => selectedMappings.All(m =>
            {
                var role = Role(P(x, "resolution"), P(m, "role").GetString()!);
                return B(role, "isEligible") && P(role, "accountId").GetGuid() == P(m, "accountId").GetGuid()
                    && P(P(role, "reference"), "sourceVersion").GetInt64() >= P(m, "requiredAccountVersion").GetInt64();
            }), code + " observed selected account references");
            var profile = await j.Create("/api/v1/finance/posting-profiles", new { code, name = code, mappings });
            return await j.Post($"/api/v1/finance/posting-profiles/{Id(profile)}/release", new { }, HttpStatusCode.OK, Etag(profile));
        }
        var baseProfile = await ReleaseProfile("BASE", baseMappings);
        await j.Create("/api/v1/finance/accounting-assignments", new { targetKind = "Part", targetId = Id(part), profileId = Id(baseProfile), profileVersion = Version(baseProfile), effectiveFrom = date });
        var warehouseProfiles = new List<JsonElement>();
        for (var n = 0; n < 2; n++)
        {
            var asset = n == 0 ? accounts["InventoryAsset"] : destinationAsset;
            await j.WaitPost(PreviewPath, new { partId = Id(part), effectiveDate = date, draftOverrides = new[] { Mapping("InventoryAsset", asset) } }, x => B(Role(P(x, "resolution"), "InventoryAsset"), "isEligible"), "warehouse inventory account projection");
            var profile = await ReleaseProfile("WH" + n, new[] { Mapping("InventoryAsset", asset) });
            warehouseProfiles.Add(profile);
            await j.Create("/api/v1/finance/accounting-assignments", new { targetKind = "Warehouse", targetId = Id(warehouses[n]), siteId = Id(sites[n]), profileId = Id(profile), profileVersion = Version(profile), effectiveFrom = date });
        }
        var transitProfile = await ReleaseProfile("TRANSIT", new[] { Mapping("InventoryInTransit", accounts["InventoryInTransit"]) });
        await j.Create("/api/v1/finance/accounting-assignments", new { targetKind = "Company", targetId = TestApplication.CompanyId, profileId = Id(transitProfile), profileVersion = Version(transitProfile), effectiveFrom = date });

        var types = new List<JsonElement>();
        var typePolicies = new List<JsonElement>();
        foreach (var direction in new[] { "Increase", "Decrease" })
        {
            var values = new { code = direction, name = direction + " count", direction, requiresApproval = true, requiresReason = true, allowManualAdjustment = true, allowCycleCount = true, allowPhysicalInventory = true };
            await j.WaitPost("/api/v1/cost-adjustment-types/validate", values, Ready, "costing company snapshot");
            var type = await j.Create("/api/v1/cost-adjustment-types", new { values });
            types.Add(type);
            Assert.Equal(TestApplication.UserId, P(P(type, "audit"), "createdBy").GetGuid());
            Assert.Equal(direction, P(P(type, "values"), "direction").GetString());
            Assert.True(B(P(type, "values"), "requiresApproval"));
            Assert.True(B(P(type, "values"), "requiresReason"));
            Assert.True(B(P(type, "values"), "allowManualAdjustment"));
            Assert.True(B(P(type, "values"), "allowCycleCount"));
            Assert.True(B(P(type, "values"), "allowPhysicalInventory"));
            Assert.DoesNotContain("OffsetAccount", type.GetRawText(), StringComparison.OrdinalIgnoreCase);
            await j.WaitGet($"/api/v1/cost-adjustment-types/options?direction={direction}", x => Items(x).Any(r => Id(r) == Id(type) && B(r, "isSelectable")), "owner adjustment type selector");
            await j.WaitGet("/api/v1/finance/adjustment-type-references/options", x => Items(x).Any(r => Id(r) == Id(type) && Version(r) == Version(type) && B(r, "isSelectable")), "finance selected type source version");
            var role = direction == "Increase" ? "InventoryAdjustmentGain" : "InventoryAdjustmentLoss";
            var policy = await j.Create("/api/v1/finance/adjustment-posting-policies", new { code = direction, name = direction + " finance policy", revision = 1, adjustmentTypeId = Id(type), requiredTypeVersion = Version(type), currencyId = Id(usd), requiredCurrencyVersion = Version(usd), effectiveFrom = date, mappings = new[] { Mapping(role, accounts[role]) } });
            Assert.Equal(Id(policy), P(policy, "familyId").GetGuid());
            policy = await j.Post($"/api/v1/finance/adjustment-posting-policies/{Id(policy)}/release", new { }, HttpStatusCode.OK, Etag(policy));
            typePolicies.Add(policy);
            Assert.True(B(policy, "isReleased"));
            Assert.Equal(Version(type), P(P(policy, "typeReference"), "sourceVersion").GetInt64());
            await j.WaitGet($"/api/v1/finance/adjustment-posting-policies/options?adjustmentTypeId={Id(type)}&effectiveDate={date}", x => Items(x).Any(r => Id(r) == Id(policy) && Version(r) == Version(policy) && B(r, "isSelectable")), "released policy selector");
        }
        object Adjustment(JsonElement type, decimal value, object? transactionOverride = null, string? reason = "HTTP count illustration") => new
        {
            transactionKind = "Adjustment", partId = Id(part), siteId = Id(sites[0]), warehouseId = Id(warehouses[0]), effectiveDate = date,
            adjustmentTypeId = Id(type), requiredAdjustmentTypeVersion = Version(type), value, quantity = 2,
            currencyId = Id(usd), adjustmentOrigin = "Manual", adjustmentReason = reason, transactionOverride
        };
        for (var n = 0; n < 2; n++)
        {
            var positive = n == 0;
            var preview = await j.Post(PreviewPath, Adjustment(types[n], positive ? 26m : -26m));
            Assert.True(Ready(preview), preview.GetRawText());
            Assert.Contains(P(preview, "issues").EnumerateArray(), issue => P(issue, "code").GetString() == "ApprovalRequiredForExecution" && P(issue, "severity").GetString() == "Warning");
            Assert.DoesNotContain(P(preview, "issues").EnumerateArray(), issue => P(issue, "code").GetString() == "ReasonRequiredForExecution");
            AssertLines(preview, 2, 26m);
            AssertLine(preview, positive ? "Debit" : "Credit", Id(accounts["InventoryAsset"]));
            AssertLine(preview, positive ? "Credit" : "Debit", Id(accounts[positive ? "InventoryAdjustmentGain" : "InventoryAdjustmentLoss"]));
            var trace = Assert.Single(P(P(preview, "adjustmentOffset"), "trace").EnumerateArray());
            Assert.Equal("AdjustmentTypePolicy", P(trace, "kind").GetString());
            Assert.Equal(Id(typePolicies[n]), Id(trace));
            Assert.Equal(Version(typePolicies[n]), Version(trace));
            Assert.Equal(P(typePolicies[n], "familyId").GetGuid(), P(trace, "profileId").GetGuid());
            Assert.Equal(1, P(trace, "profileVersion").GetInt64());
        }
        var reasonWarning = await j.Post(PreviewPath, Adjustment(types[0], 26m, reason: null));
        Assert.True(Ready(reasonWarning)); // Preview is not execution approval or reason enforcement.
        Assert.Contains(P(reasonWarning, "issues").EnumerateArray(), issue => P(issue, "code").GetString() == "ReasonRequiredForExecution" && P(issue, "severity").GetString() == "Warning");
        // Generic part gain/loss mappings exist in BASE, but cannot replace a missing type policy.
        var missingType = await j.Create("/api/v1/cost-adjustment-types", new { values = new { code = "NOPOLICY", name = "No finance policy", direction = "Increase", requiresApproval = false, requiresReason = false } });
        await j.WaitGet("/api/v1/finance/adjustment-type-references/options", x => Items(x).Any(r => Id(r) == Id(missingType)), "missing-policy type projection");
        var missing = await j.Post(PreviewPath, Adjustment(missingType, 26m));
        Assert.False(Ready(missing));
        Assert.Contains("AdjustmentPolicyMissing", missing.GetRawText());
        Assert.Equal(JsonValueKind.Null, P(P(missing, "adjustmentOffset"), "accountId").ValueKind);

        await j.WaitPost(PreviewPath, new { partId = Id(part), effectiveDate = date, draftOverrides = new[] { Mapping("InventoryAdjustmentGain", overrideGain) } }, x => B(Role(P(x, "resolution"), "InventoryAdjustmentGain"), "isEligible"), "authorized alternate gain observed");
        var overridden = await j.Post(PreviewPath, Adjustment(types[0], 26m, Mapping("InventoryAdjustmentGain", overrideGain)));
        Assert.True(Ready(overridden), overridden.GetRawText());
        AssertLine(overridden, "Credit", Id(overrideGain));
        var overrideOffset = P(overridden, "adjustmentOffset");
        Assert.Equal(Version(overrideGain), P(P(overrideOffset, "reference"), "sourceVersion").GetInt64());
        var overrideTrace = Assert.Single(P(overrideOffset, "trace").EnumerateArray());
        Assert.Equal("TransactionOverride", P(overrideTrace, "kind").GetString());
        Assert.Equal(Id(part), Id(overrideTrace));
        Assert.Equal(Version(types[0]), P(P(overrideTrace, "sourceReference"), "sourceVersion").GetInt64());
        var readerPreview = await j.Post(PreviewPath, Adjustment(types[0], 26m), apiKey: TestApplication.AccountingReaderKey);
        Assert.True(Ready(readerPreview), readerPreview.GetRawText());
        var deniedOverride = await j.Post(PreviewPath, Adjustment(types[0], 26m, Mapping("InventoryAdjustmentGain", overrideGain)), HttpStatusCode.Forbidden, apiKey: TestApplication.AccountingReaderKey);
        Assert.Contains("permission_denied", deniedOverride.GetRawText()); // Same reader succeeds without the override.
        await j.Post("/api/v1/cost-adjustment-types", new { values = new { code = "DENIED", name = "Denied" } }, HttpStatusCode.Forbidden, apiKey: TestApplication.ReaderKey);
        await j.Post("/api/v1/finance/adjustment-posting-policies", new { code = "DENIED" }, HttpStatusCode.Forbidden, apiKey: TestApplication.ReaderKey);
        foreach (var rejected in new[]
        {
            (Mapping: (object)new { role = "InventoryAdjustmentGain", mode = "Inherit" }, Code: "InvalidTransactionOverride"),
            (Mapping: (object)new { role = "InventoryAdjustmentGain", mode = "Override", accountId = Id(overrideGain), requiredAccountVersion = Version(overrideGain) + 100 }, Code: "ReferenceNotReady"),
            (Mapping: Mapping("InventoryAdjustmentLoss", accounts["InventoryAdjustmentLoss"]), Code: "InvalidTransactionOverride"),
            (Mapping: Mapping("InventoryAdjustmentGain", accounts["InventoryAsset"]), Code: "AccountNotEligible")
        })
        {
            var error = await j.Post(PreviewPath, Adjustment(types[0], 26m, rejected.Mapping), HttpStatusCode.UnprocessableEntity);
            Assert.Contains(rejected.Code, error.GetRawText()); // Not a successful type-policy fallback.
        }
        foreach (var rejected in new[] { (Account: inactiveGain, Code: "AccountNotEligible"), (Account: foreignGain, Code: "AccountCurrencyIncompatible") })
        {
            await j.WaitPost(PreviewPath, new { partId = Id(part), effectiveDate = date, draftOverrides = new[] { Mapping("InventoryAdjustmentGain", rejected.Account) } }, x => P(Role(P(x, "resolution"), "InventoryAdjustmentGain"), "reference").ValueKind == JsonValueKind.Object, "invalid explicit account projection observed");
            var error = await j.Post(PreviewPath, Adjustment(types[0], 26m, Mapping("InventoryAdjustmentGain", rejected.Account)), HttpStatusCode.UnprocessableEntity);
            Assert.Contains(rejected.Code, error.GetRawText());
        }
        // Strict owner DTOs reject body scope/audit and legacy GL authority rather than trusting it.
        await j.Post("/api/v1/cost-adjustment-types", new { tenantId = Guid.NewGuid(), companyId = Guid.NewGuid(), values = new { code = "SPOOF", name = "Spoof" } }, HttpStatusCode.BadRequest);
        await j.Post("/api/v1/cost-adjustment-types", new { values = new { code = "LEGACY", name = "Legacy", defaultOffsetAccountId = Id(overrideGain) } }, HttpStatusCode.BadRequest);

        Assert.NotEqual(Id(accounts["InventoryAsset"]), Id(destinationAsset));
        foreach (var useTransit in new[] { false, true })
        {
            var transfer = await j.WaitPost(PreviewPath, new { transactionKind = "Transfer", partId = Id(part), effectiveDate = date, sourceSiteId = Id(sites[0]), sourceWarehouseId = Id(warehouses[0]), destinationSiteId = Id(sites[1]), destinationWarehouseId = Id(warehouses[1]), quantity = 2, value = 26m, currencyId = Id(usd), useTransit }, Ready, "independent warehouse transfer readiness");
            AssertLines(transfer, useTransit ? 4 : 2, 26m);
            AssertLine(transfer, "Credit", Id(accounts["InventoryAsset"]));
            AssertLine(transfer, "Debit", Id(destinationAsset));
            for (var n = 0; n < 2; n++)
            {
                var resolution = P(transfer, n == 0 ? "sourceResolution" : "destinationResolution");
                Assert.Equal(sourceVersion, P(resolution, "partSourceVersion").GetInt64());
                Assert.Equal(Id(sites[n]), P(P(resolution, "context"), "siteId").GetGuid());
                Assert.Equal(Id(warehouses[n]), P(P(resolution, "context"), "warehouseId").GetGuid());
                Assert.Contains(P(Role(resolution, "InventoryAsset"), "trace").EnumerateArray(), t => P(t, "kind").GetString() == "Warehouse" && Id(t) == Id(warehouses[n]) && P(t, "profileId").GetGuid() == Id(warehouseProfiles[n]) && P(t, "profileVersion").GetInt64() == Version(warehouseProfiles[n]));
            }
            if (useTransit)
            {
                AssertLine(transfer, "Debit", Id(accounts["InventoryInTransit"]));
                AssertLine(transfer, "Credit", Id(accounts["InventoryInTransit"]));
                Assert.Contains(P(P(transfer, "transitAccount"), "trace").EnumerateArray(), t => P(t, "kind").GetString() == "Company" && Id(t) == TestApplication.CompanyId && P(t, "profileId").GetGuid() == Id(transitProfile) && P(t, "profileVersion").GetInt64() == Version(transitProfile));
                foreach (var stage in new[] { "Dispatch", "Receive" })
                {
                    var leg = P(transfer, "lines").EnumerateArray().Where(l => P(l, "stage").GetString() == stage).ToArray();
                    Assert.Equal(2, leg.Length);
                    Assert.Equal(26m, leg.Where(l => P(l, "side").GetString() == "Debit").Sum(l => P(l, "amount").GetDecimal()));
                    Assert.Equal(26m, leg.Where(l => P(l, "side").GetString() == "Credit").Sum(l => P(l, "amount").GetDecimal()));
                    Assert.All(leg, l => Assert.Equal(Id(warehouses[stage == "Dispatch" ? 0 : 1]), P(l, "warehouseId").GetGuid()));
                }
            }
        }
        Assert.Equal(sourceVersion, Version(await j.Get(partPath)));
        Assert.Equal("Draft", P(await j.Get(partPath), "setupStatus").GetString());
        Assert.Equal(Version(costPolicy), Version(await j.Get($"/api/v1/part-costing-policies/{Id(costPolicy)}")));
        foreach (var account in accounts.Values.Concat(new[] { destinationAsset, overrideGain, inactiveGain, foreignGain }))
            Assert.Equal(Version(account), Version(await j.Get($"/api/v1/finance/gl-accounts/{Id(account)}")));
        foreach (var profile in warehouseProfiles.Concat(new[] { baseProfile, transitProfile }))
            Assert.Equal(Version(profile), Version(await j.Get($"/api/v1/finance/posting-profiles/{Id(profile)}")));
        for (var n = 0; n < 2; n++)
        {
            Assert.Equal(Version(types[n]), Version(await j.Get($"/api/v1/cost-adjustment-types/{Id(types[n])}")));
            Assert.Equal(Version(typePolicies[n]), Version(await j.Get($"/api/v1/finance/adjustment-posting-policies/{Id(typePolicies[n])}")));
        }
        var metadata = await j.Get("/api/v1/finance/accounting-resolution/preview/metadata");
        Assert.Equal("finance.itemaccounting.transaction-override", P(metadata, "overridePermission").GetString());
        Assert.True(B(metadata, "noSideEffects"));
        Assert.False(B(metadata, "postingAuthorized"));
    }

    private static JsonElement P(JsonElement value, string name) => value.EnumerateObject().Single(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    private static Guid Id(JsonElement value) => P(value, "id").GetGuid();
    private static long Version(JsonElement value) => P(value, "version").GetInt64();
    private static string Etag(JsonElement value) => "\"" + Version(value) + "\"";
    private static bool B(JsonElement value, string name) => P(value, name).GetBoolean();
    private static bool Ready(JsonElement value) => B(value, "isReady");
    private static JsonElement[] Items(JsonElement value) => P(value, "items").EnumerateArray().ToArray();
    private static object Mapping(string role, JsonElement account) => new { role, mode = "Override", accountId = Id(account), requiredAccountVersion = Version(account) };
    private static JsonElement Role(JsonElement resolution, string role) => P(resolution, "roles").EnumerateArray().Single(r => P(r, "role").GetString() == role);
    private static void AssertLine(JsonElement preview, string side, Guid account) => Assert.Contains(P(preview, "lines").EnumerateArray(), l => P(l, "side").GetString() == side && P(l, "accountId").GetGuid() == account);
    private static void AssertLines(JsonElement preview, int count, decimal amount)
    {
        var lines = P(preview, "lines").EnumerateArray().ToArray();
        Assert.Equal(count, lines.Length);
        Assert.All(lines, l => { Assert.Equal(amount, P(l, "amount").GetDecimal()); Assert.True(B(l, "isEligible")); });
        Assert.Equal(lines.Where(l => P(l, "side").GetString() == "Debit").Sum(l => P(l, "amount").GetDecimal()), lines.Where(l => P(l, "side").GetString() == "Credit").Sum(l => P(l, "amount").GetDecimal()));
    }

    private sealed class Journey(HttpClient client)
    {
        private readonly string prefix = "transactions-" + Guid.NewGuid().ToString("N") + "-";
        private int sequence;
        public Task<JsonElement> Get(string path) => Send(HttpMethod.Get, path, null, HttpStatusCode.OK);
        public Task<JsonElement> Create(string path, object body, string? etag = null) => Post(path, body, HttpStatusCode.Created, etag);
        public Task<JsonElement> Post(string path, object body, HttpStatusCode status = HttpStatusCode.OK, string? etag = null, string? apiKey = null) => Send(HttpMethod.Post, path, body, status, etag, apiKey);
        private async Task<JsonElement> Send(HttpMethod method, string path, object? body, HttpStatusCode status, string? etag = null, string? apiKey = null)
        {
            using var response = await HttpJourneyTests.Request(client, method, path, body, method == HttpMethod.Get ? null : prefix + ++sequence, etag, apiKey);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == status, $"{method} {path}: expected {(int)status}, got {(int)response.StatusCode}. Exact response:\n{text}");
            using var json = JsonDocument.Parse(text);
            var result = json.RootElement.Clone();
            if (status == HttpStatusCode.Created || (etag is not null && status == HttpStatusCode.OK)) Assert.Equal(Etag(result), response.Headers.ETag?.Tag);
            return result;
        }
        public Task<JsonElement> WaitGet(string path, Func<JsonElement, bool> condition, string because) => Wait(() => Get(path), condition, because);
        public Task<JsonElement> WaitPost(string path, object body, Func<JsonElement, bool> condition, string because) => Wait(() => Post(path, body), condition, because);
        public async Task<JsonElement> CreateWhenReady(string path, object body)
        {
            var clock = Stopwatch.StartNew();
            string text;
            do
            {
                using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path, body, prefix + ++sequence);
                text = await response.Content.ReadAsStringAsync();
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    using var json = JsonDocument.Parse(text);
                    var result = json.RootElement.Clone();
                    Assert.Equal(Etag(result), response.Headers.ETag?.Tag);
                    return result;
                }
                Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity && (text.Contains("ReferenceNotReady", StringComparison.Ordinal) || text.Contains("CurrencyReferenceNotReady", StringComparison.Ordinal)), $"POST {path}: {(int)response.StatusCode}\n{text}");
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100); // Backoff only after an observed not-ready response.
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Owner reference not ready within 30s: {path}\n{text}");
            throw new InvalidOperationException("Unreachable");
        }
        private static async Task<JsonElement> Wait(Func<Task<JsonElement>> observe, Func<JsonElement, bool> condition, string because)
        {
            var clock = Stopwatch.StartNew();
            JsonElement last;
            do
            {
                last = await observe();
                if (condition(last)) return last;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100); // Bounded polling of actual owner evidence; never a blind setup delay.
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Condition not met within 30s: {because}\n{last.GetRawText()}");
            return last;
        }
    }
}
