using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>
/// Real-host HTTP journeys only. Contracts read from Inventory.Items CapabilitySetup,
/// SetupModels, ActivationEndpoints/ActivationOperations and Finance.ItemAccounting
/// AccountingService/Resolver/Endpoints. No business-row seeding, store reads, fake
/// evidence, warehouse/site/costing/method setup, receipts or posting engines.
/// </summary>
public sealed class ServicePartJourneyTests
{
    [Theory]
    [InlineData("Purchased", "NonStock")]
    [InlineData("Purchased", "Service")]
    [InlineData("Service", "Service")]
    public async Task NonStockCapabilitiesInheritExpenseRevenueAndActivateWithoutStockSetup(string itemType, string productType)
    {
        await using var j = new Journey();
        await j.Bootstrap(itemType, productType);
        AssertCapabilities(j.Part);
        var draft = await j.WaitGet(j.PartPath, OnlyAccountingMissing, "structural company/currency/UOM prerequisites");
        Assert.False(Ready(P(draft, "validation")));
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.UnprocessableEntity, Etag(draft));
        await j.ConfigureFinance();
        var ownedGroup = await j.Get($"/api/v1/inventory/item-groups/{Id(j.Group)}");
        Assert.Equal(Id(j.ParentGroup), P(ownedGroup, "parentId").GetGuid());
        Assert.Equal(Id(j.Group), P(draft, "itemGroupId").GetGuid());
        var resolution = await j.WaitGet(j.ReadinessPath, Ready, "inherited expense/revenue readiness");
        j.AssertResolution(resolution, Version(draft));
        var part = await j.CaptureAndWait();
        Assert.Equal(Version(draft), Version(part));
        var evidence = Assert.Single(P(part, "evidence").EnumerateArray(), x => P(x, "kind").GetString() == "Accounting");
        Assert.True(P(evidence, "isReady").GetBoolean());
        Assert.Equal(Version(part), P(evidence, "partSourceVersion").GetInt64());
        Assert.DoesNotContain(P(part, "evidence").EnumerateArray(), x => P(x, "kind").GetString() == "Costing");
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.Forbidden, Etag(part), TestApplication.ReaderKey);
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.PreconditionFailed, "\"999999\"");
        var active = await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.OK, Etag(part));
        Assert.Equal("Active", P(active, "setupStatus").GetString());
        Assert.Equal(Version(part) + 1, Version(active));
        AssertCapabilities(active);
        // Activation publishes a new source; certify that version rather than accepting old readiness.
        resolution = await j.WaitGet(j.ReadinessPath, x => Ready(x) && P(x, "partSourceVersion").GetInt64() == Version(active), "exact active finance source");
        j.AssertResolution(resolution, Version(active));
        await j.CaptureAndWait();
        await j.WaitGet($"/api/v1/inventory/parts/options?ids={Id(active)}", x => Items(x).Any(r => Id(r) == Id(active) && P(r, "isSelectable").GetBoolean()), "active owner selector");
        Assert.Empty(Items(await j.Get(j.PartPath + "/sites")));
        Assert.Empty(Items(await j.Get(j.PartPath + "/warehouses")));
    }

    [Theory]
    [InlineData("Purchased", "NonStock")]
    [InlineData("Purchased", "Service")]
    [InlineData("Service", "Service")]
    public async Task DurableActivationWaitsForActualFinanceThenExplicitRetryActivatesRealPart(string itemType, string productType)
    {
        await using var j = new Journey();
        await j.Bootstrap(itemType, productType);
        var part = await j.WaitGet(j.PartPath, OnlyAccountingMissing, "known structural references without a posting profile");
        var operationId = Guid.NewGuid();
        var operation = await j.Post(j.PartPath + "/activation-operations", new { operationId, effectiveDate = j.Date, quantity = 1m }, HttpStatusCode.Accepted, Etag(part));
        Assert.Equal(operationId, Id(operation));
        // The source's durable pending-work state is WaitingForReferences, not a fabricated Pending DTO.
        Assert.Equal("WaitingForReferences", P(operation, "status").GetString());
        Assert.Equal(TestApplication.UserId, P(operation, "requestedBy").GetGuid());
        Assert.Equal("Inventory.Items.Activate", P(operation, "approvedPermission").GetString());
        Assert.Contains("Explicit permissioned retry", P(operation, "retryMode").GetString()!);
        Assert.Equal(Version(part), P(operation, "requiredPartVersion").GetInt64());
        Assert.Equal("Draft", P(operation, "requiredSetupStatus").GetString());
        var correlation = P(operation, "correlationId").GetGuid();
        Assert.NotEqual(Guid.Empty, correlation);
        Assert.Equal(1, P(operation, "attempts").GetInt32());
        Assert.Contains(P(operation, "requiredSourcePins").EnumerateArray(), x => P(x, "kind").GetString() == "Accounting" && P(x, "match").GetString() == "Minimum");
        Assert.DoesNotContain(P(operation, "requiredSourcePins").EnumerateArray(), x => new[] { "Costing", "PartWarehouse", "MethodRelease" }.Contains(P(x, "kind").GetString()));
        var path = j.PartPath + "/activation-operations/" + operationId;
        Assert.Equal(correlation, P(await j.Get(path), "correlationId").GetGuid());
        Assert.Contains(Items(await j.Get(j.PartPath + "/activation-operations")), x => Id(x) == operationId);
        Assert.Equal("Draft", P(await j.Get(j.PartPath), "setupStatus").GetString());
        await j.Post(path + "/retry", new { }, HttpStatusCode.Forbidden, Etag(operation), TestApplication.ReaderKey);
        await j.Post(path + "/retry", new { }, HttpStatusCode.PreconditionFailed, "\"999999\"");
        await j.ConfigureFinance();
        await j.CaptureAndWait();
        operation = await j.Get(path);
        var completed = await j.Post(path + "/retry", new { }, HttpStatusCode.OK, Etag(operation));
        Assert.Equal("Succeeded", P(completed, "status").GetString());
        Assert.Equal(correlation, P(completed, "correlationId").GetGuid());
        Assert.Equal(2, P(completed, "attempts").GetInt32());
        Assert.Empty(P(completed, "issues").EnumerateArray());
        var active = await j.Get(j.PartPath);
        Assert.Equal("Active", P(active, "setupStatus").GetString());
        Assert.Equal(Version(part) + 1, Version(active));
        Assert.Equal(Version(active), P(completed, "resultPartVersion").GetInt64());
        Assert.Contains(P(completed, "observedSourcePins").EnumerateArray(), x => P(x, "kind").GetString() == "Accounting" && P(x, "observedVersion").GetInt64() > 0);
        Assert.Equal("Succeeded", P(await j.Get(path), "status").GetString());
        var audit = await j.Get(j.PartPath + "/audit");
        Assert.Equal(TestApplication.UserId, P(audit, "createdBy").GetGuid());
        Assert.Equal(TestApplication.UserId, P(audit, "modifiedBy").GetGuid());
        Assert.Equal(Version(active), Version(audit));
    }

    [Theory]
    [InlineData("Serial")]
    [InlineData("Lot")]
    [InlineData("ShelfLife")]
    public async Task ServiceRejectsInventoryTrackingAndShelfLifeBodies(string policy)
    {
        await using var j = new Journey();
        await j.Bootstrap("Service", "Service");
        var rejected = await j.Post("/api/v1/inventory/parts", new
        {
            partNumber = "BAD-" + policy, name = "Invalid service stock policy", itemGroupId = Id(j.Group), baseUomId = Id(j.Uom),
            itemType = "Service", productType = "Service", serialTracking = policy == "Serial" ? "SerialAtAllTransactions" : "None",
            lotTracking = policy == "Lot" ? "LotAtAllTransactions" : "None", isShelfLifeControlled = policy == "ShelfLife", shelfLifeDays = policy == "ShelfLife" ? (int?)30 : null
        }, HttpStatusCode.UnprocessableEntity);
        Assert.Contains(policy == "ShelfLife" ? "StockPolicyNotApplicable" : "IncompatibleTracking", rejected.GetRawText());
        Assert.Equal(1, Version(await j.Get(j.PartPath)));
    }

    [Fact]
    public async Task ServiceStockingPolicyBodyIsRejectedWithoutCreatingAnySiteOrWarehouse()
    {
        await using var j = new Journey();
        await j.Bootstrap("Service", "Service");
        // The capability owner rejects stocking before projected-reference validation;
        // no site, warehouse or part-site is created to exercise this negative contract.
        var rejected = await j.Post(j.PartPath + "/sites", new { referenceId = Guid.NewGuid(), isStocked = true, safetyStockQty = 1m }, HttpStatusCode.UnprocessableEntity, Etag(j.Part));
        Assert.Contains("StockPolicyNotApplicable", rejected.GetRawText());
        Assert.Empty(Items(await j.Get(j.PartPath + "/sites")));
        Assert.Equal(Version(j.Part), Version(await j.Get(j.PartPath)));
    }

    [Fact]
    public async Task ChangedCompanyCurrencyAndInactiveCurrencyBlockExactServiceReadiness()
    {
        await using var j = new Journey();
        await j.Bootstrap("Service", "Service");
        await j.ConfigureFinance();
        var part = await j.CaptureAndWait();
        var eur = await j.Post("/api/v1/currencies", new { code = "EUR", name = "Euro", symbol = "€", decimalPlaces = 2 }, HttpStatusCode.Created);
        j.Company = await j.Put($"/api/v1/companies/{Id(j.Company)}", new { code = "SERVICECO", name = "Service Company", defaultCurrencyId = Id(eur) }, Etag(j.Company));
        var wrongCurrency = await j.WaitGet(j.ReadinessPath, x => P(x, "baseCurrencyId").ValueKind == JsonValueKind.String && P(x, "baseCurrencyId").GetGuid() == Id(eur) && P(P(x, "companyReference"), "sourceVersion").GetInt64() == Version(j.Company), "authoritative company currency change");
        Assert.False(Ready(wrongCurrency));
        Assert.Contains(P(wrongCurrency, "roles").EnumerateArray().SelectMany(x => P(x, "issues").EnumerateArray()), x => P(x, "code").GetString() == "AccountCurrencyIncompatible");
        await j.WaitGet(j.PartPath, x => !Ready(P(x, "validation")), "old company/currency pins invalidated");
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.UnprocessableEntity, Etag(part));
        // Retiring an active company's base currency is deliberately prohibited by its owner.
        var inUse = await j.Send(HttpMethod.Put, $"/api/v1/currencies/{Id(eur)}", new { code = "EUR", name = "Euro", symbol = "€", decimalPlaces = 2, isActive = false }, HttpStatusCode.Conflict, Etag(eur));
        Assert.Contains("CurrencyInUse", inUse.GetRawText());
        Assert.Equal(Version(eur), Version(await j.Get($"/api/v1/currencies/{Id(eur)}")));
        var expenseOptions = await j.Get($"/api/v1/finance/gl-accounts/options?role=PurchaseExpense&currencyId={Id(j.Currency)}&effectiveDate={j.Date}");
        var expense = Assert.Single(Items(expenseOptions));
        var eurExpense = await j.CreateCurrencyPinnedAccount(new { code = "EUR-EXPENSE", name = "Euro expense", accountTypeId = P(expense, "accountTypeId").GetGuid(), currencyId = Id(eur), permittedRoles = new[] { "PurchaseExpense" } });
        j.Company = await j.Put($"/api/v1/companies/{Id(j.Company)}", new { code = "SERVICECO", name = "Service Company", defaultCurrencyId = Id(j.Currency) }, Etag(j.Company));
        await j.CaptureAndWait();
        j.AssertResolution(await j.Get(j.ReadinessPath), Version(part));
        // EUR is now unused as a company default; retirement is legal, but its saved
        // currency-specific account must become ineligible rather than fake-ready.
        eur = await j.Put($"/api/v1/currencies/{Id(eur)}", new { code = "EUR", name = "Euro", symbol = "€", decimalPlaces = 2, isActive = false }, Etag(eur));
        var inactiveOptions = await j.WaitGet($"/api/v1/finance/gl-accounts/options?ids={Id(eurExpense)}&role=PurchaseExpense&effectiveDate={j.Date}", x => Items(x).Any(r => Id(r) == Id(eurExpense) && !P(r, "isEligible").GetBoolean()), "Chart observes retired selected account currency");
        Assert.False(P(Assert.Single(Items(inactiveOptions)), "isEligible").GetBoolean());
        var inactivePreview = await j.WaitPreview(new { partId = Id(part), effectiveDate = j.Date, draftOverrides = new[] { new { role = "PurchaseExpense", mode = "Override", accountId = Id(eurExpense), requiredAccountVersion = Version(eurExpense) } } }, x => P(P(x, "resolution"), "roles").EnumerateArray().Any(r => P(r, "role").GetString() == "PurchaseExpense" && P(r, "issues").EnumerateArray().Any(i => P(i, "code").GetString() == "AccountNotEligible")));
        Assert.False(Ready(P(inactivePreview, "resolution")));
        // Retirement of an unrelated currency must not poison exact restored USD readiness.
        j.AssertResolution(await j.Get(j.ReadinessPath), Version(part));
    }

    [Fact]
    public async Task RequiredServiceSpecificationRevisionMustActuallyReleaseBeforeActivation()
    {
        await using var j = new Journey();
        await j.Bootstrap("Service", "Service", "RevisionRequired");
        await j.ConfigureFinance();
        // The revision issue can appear before Items receives the references required for release.
        var part = await j.WaitGet(j.PartPath, candidate =>
        {
            var issues = P(P(candidate, "validation"), "issues").EnumerateArray().ToArray();
            return issues.Any(i => P(i, "field").GetString() == "revisionControl")
                && !issues.Any(i => P(i, "field").GetString() is "companyId" or "baseUomId");
        }, "required specification revision with company and base UOM observed");
        Assert.DoesNotContain(P(P(part, "validation"), "issues").EnumerateArray(), x => P(x, "code").GetString() == "FeatureNotAvailable");
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.UnprocessableEntity, Etag(part));
        var revision = await j.Post(j.PartPath + "/revisions", new { revisionCode = "SPEC-A", specification = "Service delivery specification", effectiveFrom = j.Date, isDefault = true }, HttpStatusCode.Created, Etag(part));
        foreach (var action in new[] { "submit", "approve", "release" })
            revision = await j.Post(j.PartPath + $"/revisions/{Id(revision)}/{action}", new { }, HttpStatusCode.OK, Etag(revision));
        Assert.Equal("Released", P(revision, "status").GetString());
        part = await j.Get(j.PartPath);
        await j.WaitGet(j.ReadinessPath, x => Ready(x) && P(x, "partSourceVersion").GetInt64() == Version(part), "finance observes revision-driven parent version");
        part = await j.CaptureAndWait();
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.Forbidden, Etag(part), TestApplication.ReaderKey);
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.PreconditionFailed, "\"999999\"");
        var active = await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.OK, Etag(part));
        Assert.Equal("Active", P(active, "setupStatus").GetString());
        AssertCapabilities(active); // Specification release establishes no stock movement engine.
    }

    private static JsonElement P(JsonElement value, string name) => value.EnumerateObject().Single(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    private static Guid Id(JsonElement value) => P(value, "id").GetGuid();
    private static long Version(JsonElement value) => P(value, "version").GetInt64();
    private static string Etag(JsonElement value) => "\"" + Version(value) + "\"";
    private static bool Ready(JsonElement value) => P(value, "isReady").GetBoolean();
    private static JsonElement[] Items(JsonElement value) => P(value, "items").EnumerateArray().ToArray();
    private static bool OnlyAccountingMissing(JsonElement part)
    {
        var issues = P(P(part, "validation"), "issues").EnumerateArray().ToArray();
        return issues.Length > 0 && issues.All(x => P(x, "field").GetString() == "accounting" && P(x, "code").GetString() == "ReferenceNotReady");
    }
    private static void AssertCapabilities(JsonElement part)
    {
        var capabilities = P(part, "capabilities");
        foreach (var field in new[] { "isStocked", "requiresWarehouse", "requiresInventoryCosting", "requiresManufacturingMethod" })
            Assert.False(P(capabilities, field).GetBoolean(), part.GetRawText());
        Assert.Equal(new[] { "PurchaseExpense", "SalesRevenue" }, P(capabilities, "accountingRoleHints").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task PartLifecycleReactivationRequiresFreshFinanceEvidence()
    {
        await using var j = new Journey();
        await j.Bootstrap("Service", "Service");
        await j.WaitGet(j.PartPath, OnlyAccountingMissing, "structural prerequisites");
        await j.ConfigureFinance();
        var draft = await j.CaptureAndWait();
        var active = await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.OK, Etag(draft));
        var inactive = await j.Post(j.PartPath + "/deactivate", new { reason = "Pause" }, HttpStatusCode.OK, Etag(active));
        Assert.Equal("Inactive", P(inactive, "setupStatus").GetString());
        Assert.Equal(Version(active) + 1, Version(inactive));
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.UnprocessableEntity, Etag(inactive));
        var unchanged = await j.Get(j.PartPath);
        Assert.Equal(Version(inactive), Version(unchanged));
        Assert.Equal("Inactive", P(unchanged, "setupStatus").GetString());
        Assert.True(OnlyAccountingMissing(unchanged), unchanged.GetRawText());

        var returned = await j.Post(j.PartPath + "/return-to-draft", new { }, HttpStatusCode.OK, Etag(unchanged));
        Assert.Equal("Draft", P(returned, "setupStatus").GetString());
        Assert.Equal(Version(inactive) + 1, Version(returned));
        Assert.True(OnlyAccountingMissing(returned), returned.GetRawText());
        await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.UnprocessableEntity, Etag(returned));
        var ready = await j.CaptureAndWait();
        Assert.Equal(Version(returned), Version(ready));
        Assert.Equal("Draft", P(ready, "setupStatus").GetString());
        var reactivated = await j.Post(j.PartPath + "/activate", new { }, HttpStatusCode.OK, Etag(ready));
        Assert.Equal("Active", P(reactivated, "setupStatus").GetString());
        Assert.Equal(Version(ready) + 1, Version(reactivated));
    }

    private sealed class Journey : IAsyncDisposable
    {
        private readonly TestApplication app = new();
        private readonly HttpClient client;
        private readonly string prefix = "service-" + Guid.NewGuid().ToString("N") + "-";
        private int sequence;
        public string Date { get; } = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        public JsonElement Currency { get; set; }
        public JsonElement Company { get; set; }
        public JsonElement Uom { get; private set; }
        public JsonElement ParentGroup { get; private set; }
        public JsonElement Group { get; private set; }
        public JsonElement Part { get; private set; }
        private JsonElement profile;
        private readonly Dictionary<string, JsonElement> accounts = new();
        public string PartPath => $"/api/v1/inventory/parts/{Id(Part)}";
        public string ReadinessPath => $"/api/v1/finance/parts/{Id(Part)}/accounting-readiness?effectiveDate={Date}";
        public Journey() => client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        public async Task Bootstrap(string itemType, string productType, string revisionControl = "None")
        {
            var tenant = await Post("/api/v1/tenants", new { code = "SERVICE", name = "Service journey", timeZoneId = "UTC", locale = "en-US", tenantId = Guid.NewGuid(), companyId = Guid.NewGuid() }, HttpStatusCode.Created);
            Assert.Equal(TestApplication.TenantId, Id(tenant));
            Currency = await Post("/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 }, HttpStatusCode.Created);
            Company = await Post("/api/v1/companies", new { id = Guid.NewGuid(), tenantId = Guid.NewGuid(), code = "SERVICECO", name = "Service Company", defaultCurrencyId = Id(Currency) }, HttpStatusCode.Created);
            Assert.Equal(TestApplication.CompanyId, Id(Company));
            Uom = await Post("/api/v1/uoms", new { code = "EA", name = "Service quantity", symbol = "ea", uomClass = "Quantity", decimalPlaces = 0 }, HttpStatusCode.Created);
            ParentGroup = await Post("/api/v1/inventory/item-groups", new { code = "SVC", name = "Services" }, HttpStatusCode.Created);
            Group = await Post("/api/v1/inventory/item-groups", new { code = "DELIVERY", name = "Service delivery", parentId = Id(ParentGroup) }, HttpStatusCode.Created);
            Part = await Post("/api/v1/inventory/parts", new { partNumber = "SVC-PART", name = "Non-stock service", itemGroupId = Id(Group), baseUomId = Id(Uom), purchaseUomId = Id(Uom), salesUomId = Id(Uom), itemType, productType, revisionControl, tenantId = Guid.NewGuid(), companyId = Guid.NewGuid(), isStocked = true, requiresWarehouse = true }, HttpStatusCode.Created);
            Assert.Equal("Draft", P(Part, "setupStatus").GetString());
            AssertCapabilities(Part); // Caller cannot replace computed capability fields or trusted scope.
        }
        public async Task ConfigureFinance()
        {
            var mappings = new List<object>();
            foreach (var spec in new[] { (Role: "PurchaseExpense", Category: "Expense", Side: "Debit"), (Role: "SalesRevenue", Category: "Revenue", Side: "Credit") })
            {
                var type = await Post("/api/v1/finance/account-types", new { code = spec.Role, name = spec.Role, category = spec.Category, normalBalance = spec.Side }, HttpStatusCode.Created);
                // Chart has no currency-projection selector. Retry only its explicit owner
                // CurrencyReferenceNotReady rejection; never invent a projection or wait blindly.
                var account = await CreateCurrencyPinnedAccount(new { code = spec.Role, name = spec.Role, accountTypeId = Id(type), currencyId = Id(Currency), permittedRoles = new[] { spec.Role }, isActive = true, isPostingAllowed = true });
                var options = await WaitGet($"/api/v1/finance/gl-accounts/options?role={spec.Role}&currencyId={Id(Currency)}&effectiveDate={Date}", x => Items(x).Any(r => Id(r) == Id(account) && P(r, "isEligible").GetBoolean()), "eligible role account selector");
                var selected = Items(options).Single(r => Id(r) == Id(account));
                Assert.Equal(Id(Currency), P(selected, "currencyId").GetGuid());
                accounts.Add(spec.Role, selected);
                mappings.Add(new { role = spec.Role, mode = "Override", accountId = Id(selected), requiredAccountVersion = Version(selected) });
            }
            var part = await Get(PartPath);
            await WaitPost("/api/v1/finance/accounting-resolution/preview", new { partId = Id(Part), effectiveDate = Date, draftOverrides = mappings }, x => Ready(P(x, "resolution")) && P(P(x, "resolution"), "partSourceVersion").GetInt64() == Version(part), "Finance observes exact part/group/accounts/company/currency");
            profile = await Post("/api/v1/finance/posting-profiles", new { code = "SVC", name = "Expense/revenue only", mappings }, HttpStatusCode.Created);
            profile = await Post($"/api/v1/finance/posting-profiles/{Id(profile)}/release", new { }, HttpStatusCode.OK, Etag(profile));
            var profileOptions = await Get($"/api/v1/finance/posting-profiles/options?ids={Id(profile)}");
            var selectedProfile = Assert.Single(Items(profileOptions));
            Assert.True(P(selectedProfile, "isSelectable").GetBoolean());
            await Post("/api/v1/finance/accounting-assignments", new { targetKind = "ItemGroup", targetId = Id(ParentGroup), profileId = Id(selectedProfile), profileVersion = Version(selectedProfile), effectiveFrom = Date }, HttpStatusCode.Created);
        }
        public void AssertResolution(JsonElement resolution, long sourceVersion)
        {
            Assert.True(Ready(resolution), resolution.GetRawText());
            Assert.Equal(sourceVersion, P(resolution, "partSourceVersion").GetInt64());
            Assert.Equal(P(Part, "itemType").GetString(), P(resolution, "itemType").GetString());
            Assert.Equal(P(Part, "productType").GetString(), P(resolution, "productType").GetString());
            Assert.Equal(Id(Currency), P(resolution, "baseCurrencyId").GetGuid());
            Assert.Equal(Id(Currency), P(resolution, "transactionCurrencyId").GetGuid());
            Assert.Equal(Version(Company), P(P(resolution, "companyReference"), "sourceVersion").GetInt64());
            Assert.Equal(Version(Currency), P(P(resolution, "baseCurrencyReference"), "sourceVersion").GetInt64());
            Assert.Equal(new[] { "PurchaseExpense", "SalesRevenue" }, P(resolution, "requiredRoles").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x).ToArray());
            foreach (var role in accounts.Keys)
            {
                var selected = P(resolution, "roles").EnumerateArray().Single(x => P(x, "role").GetString() == role);
                Assert.True(P(selected, "isEligible").GetBoolean());
                Assert.Equal(Id(accounts[role]), P(selected, "accountId").GetGuid());
                Assert.Contains(P(selected, "trace").EnumerateArray(), x => P(x, "kind").GetString() == "ItemGroup" && Id(x) == Id(ParentGroup) && P(x, "profileId").GetGuid() == Id(profile) && P(x, "profileVersion").GetInt64() == Version(profile));
            }
        }
        public async Task<JsonElement> CaptureAndWait()
        {
            var part = await Get(PartPath);
            await WaitGet(ReadinessPath, x => Ready(x) && P(x, "partSourceVersion").GetInt64() == Version(part), "current authoritative accounting readiness");
            var capture = await Post($"/api/v1/finance/parts/{Id(Part)}/accounting-readiness/validate", new { effectiveDate = Date }, HttpStatusCode.OK);
            Assert.True(Ready(capture), capture.GetRawText());
            Assert.Equal(Version(part), P(capture, "partSourceVersion").GetInt64());
            return await WaitGet(PartPath, x => Ready(P(x, "validation")), "Items receives exact Finance observations");
        }
        public async Task<JsonElement> CreateCurrencyPinnedAccount(object body)
        {
            const string path = "/api/v1/finance/gl-accounts";
            var clock = Stopwatch.StartNew();
            string text;
            do
            {
                using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path, body, prefix + ++sequence, null, TestApplication.AdminKey);
                text = await response.Content.ReadAsStringAsync();
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    using var json = JsonDocument.Parse(text);
                    var account = json.RootElement.Clone();
                    Assert.Equal(Etag(account), response.Headers.ETag?.Tag);
                    return account;
                }
                Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity && text.Contains("CurrencyReferenceNotReady", StringComparison.Ordinal), $"POST {path}: {(int)response.StatusCode}. Exact response body:\n{text}");
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (true);
            Assert.Fail($"Chart currency prerequisite timed out. Last actual rejection:\n{text}");
            return default;
        }
        public Task<JsonElement> Get(string path) => Send(HttpMethod.Get, path, null, HttpStatusCode.OK);
        public Task<JsonElement> Post(string path, object body, HttpStatusCode status, string? etag = null, string? apiKey = null) => Send(HttpMethod.Post, path, body, status, etag, apiKey);
        public Task<JsonElement> Put(string path, object body, string etag) => Send(HttpMethod.Put, path, body, HttpStatusCode.OK, etag);
        public async Task<JsonElement> Send(HttpMethod method, string path, object? body, HttpStatusCode expected, string? etag = null, string? apiKey = null)
        {
            using var response = await HttpJourneyTests.Request(client, method, path, body, method == HttpMethod.Get ? null : prefix + ++sequence, etag, apiKey);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{method} {path}: expected {(int)expected}, got {(int)response.StatusCode}. Exact response body:\n{text}");
            using var json = JsonDocument.Parse(text);
            var result = json.RootElement.Clone();
            if (expected == HttpStatusCode.Created || expected == HttpStatusCode.Accepted || (expected == HttpStatusCode.OK && etag is not null))
                Assert.Equal(Etag(result), response.Headers.ETag?.Tag);
            if (expected == HttpStatusCode.Accepted && path.EndsWith("/activation-operations", StringComparison.Ordinal))
                Assert.Equal(path + "/" + Id(result), response.Headers.Location?.OriginalString);
            return result;
        }
        public Task<JsonElement> WaitPreview(object body, Func<JsonElement, bool> condition) => WaitPost("/api/v1/finance/accounting-resolution/preview", body, condition, "Finance observes retired selected account currency");
        public Task<JsonElement> WaitGet(string path, Func<JsonElement, bool> condition, string because) => Wait(() => Get(path), condition, because);
        private Task<JsonElement> WaitPost(string path, object body, Func<JsonElement, bool> condition, string because) => Wait(() => Post(path, body, HttpStatusCode.OK), condition, because);
        private static async Task<JsonElement> Wait(Func<Task<JsonElement>> observe, Func<JsonElement, bool> condition, string because)
        {
            var clock = Stopwatch.StartNew();
            JsonElement last;
            do
            {
                last = await observe();
                if (condition(last)) return last;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100); // Bounded polling of a real owner API, not blind setup sleeps.
            } while (true);
            Assert.Fail($"Timed out waiting for {because}. Last actual API response:\n{last.GetRawText()}");
            return last;
        }
        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }
}
