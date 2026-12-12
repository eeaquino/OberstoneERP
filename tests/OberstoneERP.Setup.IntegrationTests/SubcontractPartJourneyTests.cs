using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Real owner HTTP definition/nominal-cost journey; not dispatch, stock movement, PO or GL posting.</summary>
public sealed class SubcontractPartJourneyTests
{
    [Fact]
    public async Task ReleasedManufacturedMethodUsesFrozenUnitServiceQuoteAfterNewOfferingIsApproved()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var h = new Journey(client);
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenant = await h.Create("/api/v1/tenants", new { code = "SUB", name = "Subcontract tenant", timeZoneId = "UTC", locale = "en-US" });
        Assert.Equal(TestApplication.TenantId, Id(tenant));
        var currency = await h.Create("/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 });
        var company = await h.Create("/api/v1/companies", new { code = "SUBCO", name = "Subcontract company", defaultCurrencyId = Id(currency) });
        Assert.Equal(TestApplication.CompanyId, Id(company));
        var site = await h.Create("/api/v1/sites", new { code = "FACTORY", name = "Factory", timeZoneId = "UTC" });
        var unit = await h.Create("/api/v1/uoms", new { code = "EA", name = "Each", uomClass = 0, decimalPlaces = 0 });
        var group = await h.Create("/api/v1/inventory/item-groups", new { code = "SUB", name = "Subcontract assemblies" });
        var part = await h.Create("/api/v1/inventory/parts", new
        {
            partNumber = "COATED-ASSEMBLY", name = "Coated assembly", itemGroupId = Id(group), baseUomId = Id(unit),
            productionUomId = Id(unit), itemType = "Manufactured", productType = "Stock", revisionControl = "RevisionOptional"
        });
        var material = await h.Create("/api/v1/inventory/parts", new
        {
            partNumber = "MATERIAL", name = "Purchased material", itemGroupId = Id(group), baseUomId = Id(unit), itemType = "Purchased"
        });
        var partPath = $"/api/v1/inventory/parts/{Id(part)}";
        var revision = await h.Create(partPath + "/revisions", new { revisionCode = "A", specification = "Two pieces with subcontract coating", effectiveFrom = date, isDefault = true }, part.Tag);
        var revisionPath = partPath + $"/revisions/{Id(revision)}";
        revision = await h.Action(revisionPath, "submit");
        revision = await h.Action(revisionPath, "approve");
        Assert.Equal("Approved", P(revision.Json, "status").GetString());
        part = await h.Get(partPath);
        Assert.Equal("Draft", P(part.Json, "setupStatus").GetString());

        var supplier = await h.Create("/api/v1/suppliers", new { code = "COATER", name = "Approved coater" });
        // Approval may await only the known asynchronous owner Company reference gate.
        supplier = await h.ActionWhenReferenceReady($"/api/v1/suppliers/{Id(supplier)}", "approve");
        Assert.Equal("Approved", P(supplier.Json, "status").GetString());
        object Offering(string code, decimal price) => new
        {
            code, name = "Coating unit service", supplierId = Id(supplier), serviceType = "SubcontractOperation",
            currencyId = Id(currency), serviceUomId = Id(unit), unitPrice = price, effectiveFrom = date, effectiveTo = (DateOnly?)null
        };
        var service = await h.Create("/api/v1/supplier-services", Offering("COAT-A", 12.5m));
        var servicePath = $"/api/v1/supplier-services/{Id(service)}";
        service = await h.ActionWhenReferenceReady(servicePath, "approve");
        Assert.Equal("Approved", P(service.Json, "status").GetString());
        Assert.Equal("UnitService", P(service.Json, "pricingBasis").GetString());
        Assert.True(P(service.Json, "isEligible").GetBoolean());
        // Purchasing's approval response does not imply its Approved snapshot has reached Routing.
        // Observe the actual consumer chooser; do not retry structural invalid-quote validation errors.
        var supplierChoices = await h.Poll($"/api/v1/manufacturing/routings/references/options?kind=Supplier&ids={Id(supplier)}&partId={Id(part)}&effectiveDate={date:yyyy-MM-dd}",
            x => P(x, "items").EnumerateArray().Any(item => ApprovedReference(item, supplier)));
        Assert.Single(P(supplierChoices.Json, "items").EnumerateArray());
        var serviceChoices = await h.Poll($"/api/v1/manufacturing/routings/references/options?kind=SupplierService&ids={Id(service)}&partId={Id(part)}&effectiveDate={date:yyyy-MM-dd}&supplierId={Id(supplier)}",
            x => P(x, "items").EnumerateArray().Any(item => ApprovedReference(item, service)
                && P(item, "supplierVersion").GetInt64() == Version(supplier)));
        var selectedService = Assert.Single(P(serviceChoices.Json, "items").EnumerateArray());
        Assert.Equal(Id(supplier), P(selectedService, "supplierId").GetGuid());
        Assert.Equal(Id(currency), P(selectedService, "currencyId").GetGuid());
        Assert.Equal(Id(unit), P(selectedService, "serviceUomId").GetGuid());
        Assert.Equal(12.5m, P(selectedService, "unitPrice").GetDecimal());
        Assert.Equal("UnitService", P(selectedService, "pricingBasis").GetString());
        Assert.Equal(date.ToString("yyyy-MM-dd"), P(selectedService, "effectiveFrom").GetString());
        Assert.Equal(JsonValueKind.Null, P(selectedService, "effectiveTo").ValueKind);

        var bom = await h.Create("/api/v1/manufacturing/boms", new
        {
            code = "COATED-BOM", name = "Coated assembly BOM", versionLabel = "A", partId = Id(part), partRevisionId = Id(revision),
            siteId = Id(site), baseUomId = Id(unit), baseQuantity = 1m, yieldPercentage = 1m, effectiveFrom = date, isPrimary = true
        });
        var bomPath = $"/api/v1/manufacturing/boms/{Id(bom)}";
        bom = await h.Create(bomPath + "/components", new { partId = Id(material), uomId = Id(unit), quantity = 2m, lineNumber = 10, revisionPolicy = "None" }, bom.Tag);
        var componentId = P(P(bom.Json, "definition"), "components")[0].GetProperty("id").GetGuid();
        await h.Ready(bomPath + "/validate");
        var bomRelease = await h.Action(bomPath, "release", HttpStatusCode.Accepted);
        await h.Operation(P(bomRelease.Json, "statusUrl").GetString()!);
        bom = await h.Get(bomPath);
        Assert.Equal("Active", P(bom.Json, "status").GetString());

        var resourceGroupBody = new { code = "COATING", name = "Coating resources", siteId = Id(site), uomId = Id(unit), resourceGroup = new { allowsParallelScheduling = true } };
        await h.Ready("/api/v1/resource-groups/validate", resourceGroupBody);
        var resources = await h.Create("/api/v1/resource-groups", resourceGroupBody);
        var center = await h.Create("/api/v1/work-centers", new { code = "COATING", name = "Coating center", siteId = Id(site), workCenter = new { primaryResourceGroupId = Id(resources) } });
        var resource = await h.Create("/api/v1/resources", new
        {
            code = "COATER", name = "Coating resource", siteId = Id(site), uomId = Id(unit),
            resource = new { resourceType = 1, primaryResourceGroupId = Id(resources), dailyCapacity = 8, efficiencyFactor = 1m, concurrentOperations = 1 }
        });
        var routing = await h.Create("/api/v1/manufacturing/routings", new
        {
            code = "COATED-ROUTE", name = "Coated assembly routing", partId = Id(part), revisionId = Id(revision), siteId = Id(site),
            routingVersion = "A", effectiveFrom = date, minimumLotSize = 0m, maximumLotSize = 100m, isPrimary = true
        });
        var routingPath = $"/api/v1/manufacturing/routings/{Id(routing)}";
        routing = await h.Create(routingPath + "/operations", new
        {
            operationSequence = 10, code = "COAT", name = "Subcontract coating", workCenterId = Id(center), defaultResourceId = Id(resource),
            setupTimeHours = 99m, runTimePerUnitHours = 99m, minimumCrewSize = 1, minimumTransferQuantity = 1m,
            isSubcontract = true, supplierServiceId = Id(service), requiredSupplierVersion = Version(supplier),
            requiredServiceVersion = Version(service), serviceQuantityPerOutputUnits = 2m
        }, routing.Tag);
        var operationId = P(P(routing.Json, "operations")[0], "id").GetGuid();
        var stableOperationId = P(P(routing.Json, "operations")[0], "stableOperationId").GetGuid();
        await h.Ready(routingPath + "/validate", allowed: ["ReferenceNotReady", "RevisionNotApproved", "NoEligibleResource"]);
        routing = await h.Action(routingPath, "release");
        Assert.Equal("Active", P(routing.Json, "status").GetString());

        var family = await h.Create("/api/v1/manufacturing-methods", new { code = "COATED-METHOD", name = "Coated assembly method", partId = Id(part) });
        part = await h.Get(partPath);
        revision = await h.Get(revisionPath);
        bom = await h.Get(bomPath);
        routing = await h.Get(routingPath);
        var method = await h.Create($"/api/v1/manufacturing-methods/{Id(family)}/versions", new
        {
            versionCode = "A", definition = new
            {
                partId = Id(part), revisionId = Id(revision), siteId = Id(site), bomVersionId = Id(bom), routingVersionId = Id(routing),
                expectedPartVersion = Version(part), expectedRevisionVersion = Version(revision), expectedBomVersion = Version(bom), expectedRoutingVersion = Version(routing),
                effectiveFrom = date, minimumQuantity = 0m, maximumQuantity = 100m, isDefault = true, productionPolicy = "Manufactured", allocations = Array.Empty<object>()
            }
        });
        var methodPath = $"/api/v1/manufacturing-methods/versions/{Id(method)}";
        await h.Poll(methodPath + "/component-operation-allocations/options", x => P(x, "components").GetArrayLength() == 1 && P(x, "operations").GetArrayLength() == 1);
        method = await h.Change(methodPath + "/component-operation-allocations", new { allocations = new[] { new { componentId, operationId = stableOperationId, fraction = 1m } } }, methodPath);
        await h.Poll(methodPath, x => ReadyOrKnownReference(P(x, "readiness"), ["ReferenceNotReady"]));
        method = await h.Action(methodPath, "submit");
        method = await h.Action(methodPath, "approve");
        var release = await h.Action(methodPath, "release", HttpStatusCode.Accepted);
        await h.Operation($"/api/v1/manufacturing-engineering/operations/{Id(release)}");
        method = await h.Get(methodPath);
        Assert.Equal("Released", P(method.Json, "status").GetString());
        var frozenMethod = P(method.Json, "releaseSnapshotJson").GetString()!;
        using var snapshot = JsonDocument.Parse(frozenMethod);
        using var routingEnvelope = JsonDocument.Parse(P(snapshot.RootElement, "routingSnapshotJson").GetString()!);
        using var routingSnapshot = JsonDocument.Parse(P(routingEnvelope.RootElement, "snapshotJson").GetString()!);
        var frozenQuote = Assert.Single(P(routingSnapshot.RootElement, "subcontractQuotes").EnumerateArray());
        AssertQuote(frozenQuote);
        Assert.Contains(P(routingSnapshot.RootElement, "sourceEvidence").EnumerateArray(), x =>
            P(x, "kind").GetString() == "SupplierService" && P(x, "id").GetGuid() == Id(service) && P(x, "version").GetInt64() == Version(service));

        // Costing uses an explicit historical released-input selector; Items operational activation is not required.
        material = await h.Get($"/api/v1/inventory/parts/{Id(material)}");
        var materialPolicy = await ApprovedPolicy(h, material, currency, date);
        var costValues = new
        {
            partId = Id(material), policyId = Id(materialPolicy), policyVersion = Version(materialPolicy), partSourceVersion = Version(material),
            versionCode = "MATERIAL-10", currencyId = Id(currency), baseUomId = Id(unit), effectiveFrom = date,
            materialCost = 10m, laborCost = 0m, overheadCost = 0m, subcontractCost = 0m, freightCost = 0m, otherCost = 0m, versionType = "Current"
        };
        await h.Ready("/api/v1/standard-cost-versions/validate", costValues);
        var materialCost = await h.Create("/api/v1/standard-cost-versions", new { values = costValues });
        materialCost = await h.Action($"/api/v1/standard-cost-versions/{Id(materialCost)}", "approve");
        await ApprovedPolicy(h, part, currency, date);
        var estimateBody = new { partId = Id(part), siteId = Id(site), effectiveDate = date, quantity = 3m, currencyId = Id(currency), releasedInputId = Id(method) };
        var initial = await h.Estimate(estimateBody);
        AssertEstimate(initial.Json);
        Assert.Equal("Draft", P((await h.Get(partPath)).Json, "setupStatus").GetString());
        Assert.Equal("Approved", P((await h.Get(revisionPath)).Json, "status").GetString());

        // Approved economics cannot be edited: a distinct offering for the SAME supplier is the real owner action.
        var later = await h.Create("/api/v1/supplier-services", Offering("COAT-LATER", 99m));
        later = await h.ActionWhenReferenceReady($"/api/v1/supplier-services/{Id(later)}", "approve");
        Assert.NotEqual(Id(service), Id(later));
        Assert.Equal(Id(supplier), P(later.Json, "supplierId").GetGuid());
        Assert.Equal(99m, P(later.Json, "unitPrice").GetDecimal());
        Assert.Equal("Approved", P(later.Json, "status").GetString());
        var options = await h.Get($"/api/v1/supplier-services/options?supplierId={Id(supplier)}&effectiveOn={date:yyyy-MM-dd}");
        Assert.Contains(P(options.Json, "items").EnumerateArray(), x => P(x, "id").GetGuid() == Id(later));
        var after = await h.Send(HttpMethod.Post, "/api/v1/standard-cost-versions/estimate", estimateBody, HttpStatusCode.OK);
        AssertEstimate(after.Json);
        Assert.Equal(frozenMethod, P((await h.Get(methodPath)).Json, "releaseSnapshotJson").GetString());
        Assert.Equal(12.5m, P((await h.Get(servicePath)).Json, "unitPrice").GetDecimal());
        Assert.Empty(P((await h.Get($"/api/v1/standard-cost-versions?partId={Id(part)}")).Json, "items").EnumerateArray());

        void AssertQuote(JsonElement quote)
        {
            Assert.Equal(operationId, P(quote, "operationId").GetGuid());
            Assert.Equal(stableOperationId, P(quote, "stableOperationId").GetGuid());
            Assert.Equal(Id(supplier), P(quote, "supplierId").GetGuid());
            Assert.Equal(Version(supplier), P(quote, "supplierVersion").GetInt64());
            Assert.Equal(Id(service), P(quote, "supplierServiceId").GetGuid());
            Assert.Equal(Version(service), P(quote, "serviceVersion").GetInt64());
            Assert.Equal("COATER", P(quote, "supplierCode").GetString());
            Assert.Equal("COAT-A", P(quote, "serviceCode").GetString());
            Assert.Equal("UnitService", P(quote, "pricingBasis").GetString());
            Assert.Equal(12.5m, P(quote, "unitPrice").GetDecimal());
            Assert.Equal(2m, P(quote, "serviceQuantityPerOutputUnits").GetDecimal());
            Assert.Equal(Id(currency), P(quote, "currencyId").GetGuid());
            Assert.Equal(Id(unit), P(quote, "serviceUomId").GetGuid());
            Assert.Equal(date.ToString("yyyy-MM-dd"), P(quote, "effectiveFrom").GetString());
            Assert.Equal(JsonValueKind.Null, P(quote, "effectiveTo").ValueKind);
        }
        void AssertEstimate(JsonElement estimate)
        {
            Assert.True(P(P(estimate, "validation"), "isReady").GetBoolean(), estimate.GetRawText());
            Assert.Equal("FrozenReleasedDefinition", P(estimate, "evidenceSource").GetString());
            Assert.Equal(135m, P(estimate, "total").GetDecimal());
            var lines = P(estimate, "components").EnumerateArray().ToArray();
            Assert.Equal(2, lines.Length); // Huge timing inputs must not create hourly subcontract double-counting.
            var materialLine = Assert.Single(lines, x => P(x, "bucket").GetString() == "Material");
            Assert.Equal(Id(material), P(materialLine, "partId").GetGuid());
            Assert.Equal(6m, P(materialLine, "quantity").GetDecimal());
            Assert.Equal(10m, P(materialLine, "unitRate").GetDecimal());
            Assert.Equal(60m, P(materialLine, "value").GetDecimal());
            Assert.Equal(Version(materialCost), P(materialLine, "sourceVersion").GetInt64());
            var subcontract = Assert.Single(lines, x => P(x, "bucket").GetString() == "Subcontract");
            Assert.Equal(6m, P(subcontract, "quantity").GetDecimal());
            Assert.Equal(12.5m, P(subcontract, "unitRate").GetDecimal());
            Assert.Equal(75m, P(subcontract, "value").GetDecimal());
            Assert.Equal(Version(service), P(subcontract, "sourceVersion").GetInt64());
            Assert.Equal(operationId, P(subcontract, "operationId").GetGuid());
            AssertQuote(P(subcontract, "subcontractQuote"));
            Assert.Equal("Observed", P(P(subcontract, "companyReference"), "status").GetString());
            Assert.Equal(Version(company), P(P(subcontract, "companyReference"), "sourceVersion").GetInt64());
            Assert.NotEqual(JsonValueKind.Null, P(P(subcontract, "companyReference"), "observedAt").ValueKind);
            Assert.Equal(Id(unit), P(P(estimate, "outputEvidence"), "uomId").GetGuid());
            Assert.Equal(1m, P(P(estimate, "outputEvidence"), "toPartBaseFactor").GetDecimal());
        }
    }

    private static async Task<Response> ApprovedPolicy(Journey h, Response part, Response currency, DateOnly date)
    {
        var values = new { partId = Id(part), partSourceVersion = Version(part), mode = "Override", costingMethod = "StandardCosting", currencyId = Id(currency), effectiveFrom = date };
        await h.Ready("/api/v1/part-costing-policies/validate", values);
        var policy = await h.Create("/api/v1/part-costing-policies", new { values });
        return await h.Action($"/api/v1/part-costing-policies/{Id(policy)}", "approve");
    }
    private static bool ApprovedReference(JsonElement item, Response owner) =>
        P(item, "id").GetGuid() == Id(owner)
        && P(item, "sourceVersion").GetInt64() == Version(owner)
        && P(item, "status").GetString() == "Approved"
        && P(item, "isActive").GetBoolean()
        && !P(item, "isDeleted").GetBoolean()
        && P(P(item, "referenceState"), "status").GetString() == "Observed"
        && P(P(item, "referenceState"), "sourceVersion").GetInt64() == Version(owner)
        && P(item, "observedAt").ValueKind == JsonValueKind.String
        && P(item, "isSelectable").GetBoolean();
    private static Guid Id(Response r) => P(r.Json, "id").GetGuid();
    private static long Version(Response r) => P(r.Json, "version").GetInt64();
    private static JsonElement P(JsonElement json, string name) => json.EnumerateObject().Single(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    private static bool ReadyOrKnownReference(JsonElement validation, string[] allowed)
    {
        if (P(validation, "isReady").GetBoolean()) return true;
        var issues = P(validation, "issues").EnumerateArray().ToArray();
        Assert.NotEmpty(issues);
        Assert.All(issues, issue => Assert.Contains(P(issue, "code").GetString()!, allowed));
        return false;
    }
    private sealed record Response(JsonElement Json, string? Tag);
    private sealed class Journey(HttpClient client)
    {
        internal Task<Response> Get(string path) => Send(HttpMethod.Get, path, null, HttpStatusCode.OK);
        internal Task<Response> Create(string path, object body, string? tag = null) => Send(HttpMethod.Post, path, body, HttpStatusCode.Created, tag);
        internal async Task<Response> Change(string path, object body, string aggregate)
        {
            var current = await Get(aggregate);
            Assert.NotNull(current.Tag);
            return await Send(HttpMethod.Put, path, body, HttpStatusCode.OK, current.Tag);
        }
        internal async Task<Response> Action(string path, string action, HttpStatusCode expected = HttpStatusCode.OK)
        {
            var current = await Get(path);
            Assert.NotNull(current.Tag);
            return await Send(HttpMethod.Post, path + "/" + action, new { }, expected, current.Tag);
        }
        internal async Task<Response> Send(HttpMethod verb, string path, object? body, HttpStatusCode expected, string? tag = null)
        {
            using var response = await HttpJourneyTests.Request(client, verb, path, body, verb == HttpMethod.Get ? null : Guid.NewGuid().ToString("N"), tag);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{verb} {path}: expected {(int)expected}, actual {(int)response.StatusCode}; {text}");
            using var json = JsonDocument.Parse(text);
            return new(json.RootElement.Clone(), response.Headers.ETag?.Tag);
        }
        internal async Task<Response> Poll(string path, Func<JsonElement, bool> condition)
        {
            var clock = Stopwatch.StartNew();
            Response last;
            do
            {
                last = await Get(path);
                if (condition(last.Json)) return last;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"HTTP observation did not become ready within 30s: {path}; {last.Json.GetRawText()}");
            return last;
        }
        internal async Task Ready(string path, object? body = null, string[]? allowed = null)
        {
            var clock = Stopwatch.StartNew();
            Response last;
            do
            {
                last = await Send(HttpMethod.Post, path, body ?? new { }, HttpStatusCode.OK);
                if (ReadyOrKnownReference(last.Json, allowed ?? ["ReferenceNotReady"])) return;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Known owner reference gate did not become ready within 30s: {path}; {last.Json.GetRawText()}");
        }
        internal async Task<Response> ActionWhenReferenceReady(string path, string action)
        {
            var clock = Stopwatch.StartNew();
            string text;
            do
            {
                var current = await Get(path);
                Assert.NotNull(current.Tag);
                using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path + "/" + action, new { }, Guid.NewGuid().ToString("N"), current.Tag);
                text = await response.Content.ReadAsStringAsync();
                using var json = JsonDocument.Parse(text);
                if (response.StatusCode == HttpStatusCode.OK) return new(json.RootElement.Clone(), response.Headers.ETag?.Tag);
                Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity && P(json.RootElement, "code").GetString() == "ReferenceNotReady", $"POST {path}/{action}: {(int)response.StatusCode}; {text}");
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Known approval reference gate did not become ready within 30s: {path}; {text}");
            throw new InvalidOperationException("Unreachable after assertion failure.");
        }
        internal async Task<Response> Estimate(object body)
        {
            var clock = Stopwatch.StartNew();
            Response last;
            do
            {
                last = await Send(HttpMethod.Post, "/api/v1/standard-cost-versions/estimate", body, HttpStatusCode.OK);
                var validation = P(last.Json, "validation");
                if (P(validation, "isReady").GetBoolean()) return last;
                // RatesUnavailable is only transient while the explicitly selected method has not arrived.
                var reference = P(last.Json, "manufacturingReference");
                var allowed = P(reference, "status").GetString() == "Unknown" ? new[] { "ReferenceNotReady", "RatesUnavailable" } : new[] { "ReferenceNotReady" };
                ReadyOrKnownReference(validation, allowed);
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Selected method did not reach Costing within 30s: {last.Json.GetRawText()}");
            return last;
        }
        internal async Task Operation(string path)
        {
            var result = await Poll(path, x => P(x, "status").GetString() is "Succeeded" or "Rejected" or "Failed" or "TimedOut");
            Assert.Equal("Succeeded", P(result.Json, "status").GetString());
        }
    }
}
