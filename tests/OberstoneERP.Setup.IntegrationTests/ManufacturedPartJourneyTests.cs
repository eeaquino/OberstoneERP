using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>
/// Owner HTTP APIs only. In particular, Approved revision A precedes BOM/routing/method
/// release, and Items release follows method evidence: no Active-part prerequisite cycle.
/// The host owns schema initialization; this journey never accesses a module store.
/// </summary>
public sealed class ManufacturedPartJourneyTests
{
    [Fact]
    public async Task ApprovedManufacturedSpecificationReleasesRealDefinitionsThenBecomesOperational()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var h = new Journey(client);
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenant = await h.Create("/api/v1/tenants", new { code = "MFG", name = "Manufacturing tenant", timeZoneId = "UTC", locale = "en-US" });
        Assert.Equal(TestApplication.TenantId, Id(tenant));
        var currency = await h.Create("/api/v1/currencies", new { code = "USD", name = "US Dollar", symbol = "$", decimalPlaces = 2 });
        var company = await h.Create("/api/v1/companies", new { code = "MFGCO", name = "Manufacturing company", defaultCurrencyId = Id(currency) });
        Assert.Equal(TestApplication.CompanyId, Id(company));
        var site = await h.Create("/api/v1/sites", new { code = "FACTORY", name = "Factory", timeZoneId = "UTC" });
        var unit = await h.Create("/api/v1/uoms", new { code = "EA", name = "Each", uomClass = 0, decimalPlaces = 0 });
        var weight = await h.Create("/api/v1/uoms", new { code = "KG", name = "Kilogram", uomClass = 1, decimalPlaces = 3 });
        var group = await h.Create("/api/v1/inventory/item-groups", new { code = "MFG", name = "Manufacturing" });
        var part = await h.Create("/api/v1/inventory/parts", new
        {
            partNumber = "ASSEMBLY-A", name = "Assembly", itemGroupId = Id(group), baseUomId = Id(unit),
            productionUomId = Id(unit), itemType = "Manufactured", productType = "Stock", revisionControl = "RevisionOptional"
        });
        var componentPart = await h.Create("/api/v1/inventory/parts", new
        {
            partNumber = "COMPONENT", name = "Material component", itemGroupId = Id(group), baseUomId = Id(unit)
        });
        var partPath = $"/api/v1/inventory/parts/{Id(part)}";
        var warehouse = await h.CreateWhenReferenceReady("/api/v1/warehouses", new { code = "FACTORYWH", name = "Factory warehouse", siteId = Id(site), warehouseType = "Standard" });
        // Complete all part-owned children before approval: each bumps the parent source version.
        var partSite = await h.Create(partPath + "/sites", new { referenceId = Id(site), defaultWarehouseId = Id(warehouse), isManufacturable = true, isStocked = true }, part.Tag);
        part = await h.Get(partPath);
        await h.Create(partPath + "/warehouses", new { referenceId = Id(warehouse), itemSiteId = Id(partSite), isStocked = true }, part.Tag);
        part = await h.Get(partPath);
        var revision = await h.Create(partPath + "/revisions", new
        {
            revisionCode = "A", specification = "Two material pieces assembled to specification A", effectiveFrom = date, isDefault = true
        }, part.Tag);
        var revisionPath = partPath + $"/revisions/{Id(revision)}";
        revision = await h.Action(revisionPath, "submit");
        revision = await h.Action(revisionPath, "approve");
        Assert.Equal("Approved", P(revision.Json, "status").GetString());
        Assert.Equal(TestApplication.UserId, P(revision.Json, "approvedBy").GetGuid());
        Assert.NotEqual(JsonValueKind.Null, P(revision.Json, "approvedAt").ValueKind);
        part = await h.Get(partPath);
        Assert.Equal("Draft", P(part.Json, "setupStatus").GetString());
        // Items may not release specification A before producer method evidence exists.
        await h.Action(revisionPath, "release", HttpStatusCode.UnprocessableEntity);
        Assert.Equal("Approved", P((await h.Get(revisionPath)).Json, "status").GetString());

        var bom = await h.Create("/api/v1/manufacturing/boms", new
        {
            code = "ASSEMBLY-BOM", name = "Assembly BOM", versionLabel = "A", partId = Id(part),
            partRevisionId = Id(revision), siteId = Id(site), baseUomId = Id(unit), baseQuantity = 1m,
            yieldPercentage = 1m, effectiveFrom = date, isPrimary = true
        });
        var bomPath = $"/api/v1/manufacturing/boms/{Id(bom)}";
        object Component(Guid material, Guid uom, decimal quantity, int line = 10) => new
        {
            partId = material, uomId = uom, quantity, lineNumber = line, revisionPolicy = "None", comment = "Owner-authored material"
        };
        bom = await h.Create(bomPath + "/components", Component(Id(componentPart), Id(unit), 1), bom.Tag);
        var componentId = P(P(bom.Json, "definition"), "components")[0].GetProperty("id").GetGuid();
        var componentPath = bomPath + $"/components/{componentId}";
        bom = await h.Change(HttpMethod.Put, componentPath, Component(Id(componentPart), Id(unit), 2), bomPath);
        Assert.Equal(2m, P((await h.Get(componentPath)).Json, "quantity").GetDecimal());
        // Draft CRUD returns the parent aggregate and changes its ETag, not a child ETag.
        bom = await h.Create(bomPath + "/components", Component(Id(componentPart), Id(unit), 1, 20), bom.Tag);
        var temporaryId = P(P(bom.Json, "definition"), "components")[1].GetProperty("id").GetGuid();
        bom = await h.Change(HttpMethod.Delete, bomPath + $"/components/{temporaryId}", null, bomPath);
        Assert.Single(P(P(bom.Json, "definition"), "components").EnumerateArray());

        await h.Ready(bomPath + "/validate");
        // All invalid definitions are authored through the BOM owner, not synthetic release events.
        await h.Change(HttpMethod.Put, componentPath, Component(Guid.NewGuid(), Id(unit), 2), bomPath);
        await AssertBomRejected(h, bomPath, "ReferenceNotReady");
        await h.Change(HttpMethod.Put, componentPath, Component(Id(componentPart), Id(weight), 2), bomPath);
        await h.WaitReferences("/api/v1/manufacturing/boms/references/options?kind=Uom", Id(weight));
        await AssertBomRejected(h, bomPath, "IncompatibleUom");
        await h.Change(HttpMethod.Put, componentPath, Component(Id(part), Id(unit), 2), bomPath);
        await AssertBomRejected(h, bomPath, "BomCycle");
        bom = await h.Change(HttpMethod.Put, componentPath, Component(Id(componentPart), Id(unit), 2), bomPath);
        await h.Ready(bomPath + "/validate");
        var bomReleaseKey = Guid.NewGuid().ToString("N");
        var bomRelease = await h.Send(HttpMethod.Post, bomPath + "/release", new { }, HttpStatusCode.Accepted, bom.Tag, bomReleaseKey);
        var bomOperationPath = P(bomRelease.Json, "statusUrl").GetString()!;
        Assert.Equal(bomOperationPath, bomRelease.Location);
        await h.Operation(bomOperationPath, "Succeeded");
        var replay = await h.Send(HttpMethod.Post, bomPath + "/release", new { }, HttpStatusCode.Accepted, bom.Tag, bomReleaseKey);
        Assert.Equal(bomRelease.Json.GetRawText(), replay.Json.GetRawText());
        bom = await h.Get(bomPath);
        Assert.Equal("Active", P(bom.Json, "status").GetString());
        var immutableBom = P(bom.Json, "definition").GetRawText();
        Assert.Equal(Id(unit), P(P(bom.Json, "definition"), "baseUomId").GetGuid());
        Assert.Equal(2m, P(P(bom.Json, "definition"), "components")[0].GetProperty("quantity").GetDecimal());
        await h.Send(HttpMethod.Put, componentPath, Component(Id(componentPart), Id(unit), 99), HttpStatusCode.Conflict, bom.Tag);
        Assert.Equal(immutableBom, P((await h.Get(bomPath)).Json, "definition").GetRawText());

        var resourceGroupBody = new { code = "ASSEMBLY", name = "Assembly resources", siteId = Id(site), uomId = Id(unit), resourceGroup = new { allowsParallelScheduling = true } };
        await h.Ready("/api/v1/resource-groups/validate", resourceGroupBody);
        var resourceGroup = await h.Create("/api/v1/resource-groups", resourceGroupBody);
        var workCenter = await h.Create("/api/v1/work-centers", new { code = "BENCH", name = "Assembly bench", siteId = Id(site), workCenter = new { primaryResourceGroupId = Id(resourceGroup) } });
        var resource = await h.Create("/api/v1/resources", new { code = "OPERATOR", name = "Assembly operator", siteId = Id(site), uomId = Id(unit), resource = new { resourceType = 1, primaryResourceGroupId = Id(resourceGroup), dailyCapacity = 8, efficiencyFactor = 1m, concurrentOperations = 1 } });
        var routing = await h.Create("/api/v1/manufacturing/routings", new
        {
            code = "ASSEMBLY-ROUTE", name = "Assembly routing", partId = Id(part), revisionId = Id(revision), siteId = Id(site),
            routingVersion = "A", effectiveFrom = date, minimumLotSize = 0m, maximumLotSize = 100m, isPrimary = true
        });
        var routingPath = $"/api/v1/manufacturing/routings/{Id(routing)}";
        object Operation(decimal run) => new { operationSequence = 10, code = "ASSEMBLE", name = "Assemble", workCenterId = Id(workCenter), defaultResourceId = Id(resource), setupTimeHours = 0.25m, runTimePerUnitHours = run, minimumCrewSize = 1, minimumTransferQuantity = 1m };
        routing = await h.Create(routingPath + "/operations", Operation(0.2m), routing.Tag);
        var operationId = P(routing.Json, "operations")[0].GetProperty("id").GetGuid();
        var stableOperationId = P(P(routing.Json, "operations")[0], "stableOperationId").GetGuid();
        routing = await h.Change(HttpMethod.Put, routingPath + $"/operations/{operationId}", Operation(0.1m), routingPath);
        // A draft manufactured part with Approved A MUST be sufficient here (the documented no-cycle gate).
        await h.Ready(routingPath + "/validate");
        routing = await h.Action(routingPath, "release");
        Assert.Equal("Active", P(routing.Json, "status").GetString());
        await h.Send(HttpMethod.Put, routingPath + $"/operations/{operationId}", Operation(10m), HttpStatusCode.Conflict, routing.Tag);
        Assert.Equal(0.1m, P(P(P((await h.Get(routingPath)).Json, "operations")[0], "values"), "runTimePerUnitHours").GetDecimal());

        var family = await h.Create("/api/v1/manufacturing-methods", new { code = "ASSEMBLY-METHOD", name = "Assembly method", partId = Id(part) });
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
        method = await h.Change(HttpMethod.Put, methodPath + "/component-operation-allocations", new
        {
            allocations = new[] { new { componentId, operationId = stableOperationId, fraction = 1m } }
        }, methodPath);
        await h.Poll(methodPath, x => P(P(x, "readiness"), "isReady").GetBoolean());
        method = await h.Action(methodPath, "submit");
        method = await h.Action(methodPath, "approve");
        var methodRelease = await h.Action(methodPath, "release", HttpStatusCode.Accepted);
        var methodOperationPath = $"/api/v1/manufacturing-engineering/operations/{Id(methodRelease)}";
        Assert.Equal(methodOperationPath, methodRelease.Location);
        var completed = await h.Operation(methodOperationPath, "Succeeded");
        Assert.NotEqual(Guid.Empty, P(completed.Json, "correlationId").GetGuid());
        Assert.Equal(Id(method), P(completed.Json, "targetId").GetGuid());
        method = await h.Get(methodPath);
        Assert.Equal("Released", P(method.Json, "status").GetString());
        var immutableMethod = P(method.Json, "releaseSnapshotJson").GetString()!;
        var released = JsonDocument.Parse(immutableMethod).RootElement.Clone();
        Assert.Equal(Id(unit), P(released, "outputUomId").GetGuid());
        Assert.Equal(1m, P(released, "outputBaseQuantity").GetDecimal());
        Assert.Equal(1m, P(released, "outputToPartBaseFactor").GetDecimal());
        Assert.Equal(Version(bom), P(released, "bomSourceVersion").GetInt64());
        Assert.Equal(Version(routing), P(released, "routingSourceVersion").GetInt64());
        var releasedBom = JsonDocument.Parse(P(released, "bomSnapshotJson").GetString()!).RootElement;
        var bomDocument = JsonDocument.Parse(P(releasedBom, "snapshotJson").GetString()!).RootElement;
        Assert.Equal(componentId, P(P(bomDocument, "components")[0], "id").GetGuid());
        Assert.Equal(Id(unit), P(bomDocument, "baseUomId").GetGuid());
        Assert.Contains(P(releasedBom, "sourceVersions").EnumerateArray(), x => P(x, "kind").GetString() == "Revision" && P(x, "id").GetGuid() == Id(revision));
        var releasedRouting = JsonDocument.Parse(P(released, "routingSnapshotJson").GetString()!).RootElement;
        var routingDocument = JsonDocument.Parse(P(releasedRouting, "snapshotJson").GetString()!).RootElement;
        Assert.Equal(stableOperationId, P(P(routingDocument, "operations")[0], "stableOperationId").GetGuid());
        Assert.Contains(P(releasedRouting, "sourceEvidence").EnumerateArray(), x => P(x, "kind").GetString() == "Resource" && P(x, "id").GetGuid() == Id(resource));
        Assert.Contains(P(released, "evidence").EnumerateArray(), x => P(x, "kind").GetString() == "Uom" && P(x, "id").GetGuid() == Id(unit) && P(x, "observedVersion").GetInt64() > 0 && P(x, "observedAt").ValueKind == JsonValueKind.String);
        var bomOptions = await h.Get($"/api/v1/manufacturing/boms/options?partId={Id(part)}&partRevisionId={Id(revision)}&siteId={Id(site)}");
        Assert.Contains(P(bomOptions.Json, "items").EnumerateArray(), x => P(x, "id").GetGuid() == Id(bom) && P(x, "isSelectable").GetBoolean() && P(x, "version").GetInt64() == Version(bom));
        var routingOptions = await h.Get($"/api/v1/manufacturing/routings/options?partId={Id(part)}&revisionId={Id(revision)}&siteId={Id(site)}");
        Assert.Contains(P(routingOptions.Json, "items").EnumerateArray(), x => P(x, "id").GetGuid() == Id(routing) && P(x, "status").GetString() == "Active");
        var allocationOptions = await h.Get(methodPath + "/component-operation-allocations/options");
        Assert.Equal(componentId, P(allocationOptions.Json, "components")[0].GetGuid());
        Assert.Equal(stableOperationId, P(allocationOptions.Json, "operations")[0].GetGuid());
        // Routing eligibility can arrive after its release snapshot and advance the released
        // method's ETag. Drain delivery before reading the tag for the immutability check.
        await h.WaitForDelivery("Manufacturing.Engineering");
        method = await h.Get(methodPath);
        await h.Send(HttpMethod.Put, methodPath + "/component-operation-allocations", new { allocations = Array.Empty<object>() }, HttpStatusCode.Conflict, method.Tag);
        var resolve = $"/api/v1/manufacturing-methods/effective?partId={Id(part)}&revisionId={Id(revision)}&siteId={Id(site)}&businessDate={date:yyyy-MM-dd}&quantity=1";
        var beforeRevisionRelease = await h.Get(resolve);
        Assert.False(P(beforeRevisionRelease.Json, "isReady").GetBoolean());
        Assert.Contains(P(beforeRevisionRelease.Json, "excluded").EnumerateArray(), x => P(x, "reasons").EnumerateArray().Any(r => r.GetString() == "RevisionNotOperational"));
        var evidencePath = partPath + "/manufacturing-evidence";
        await h.Poll(evidencePath, x => P(x, "items").EnumerateArray().Any(m => P(m, "id").GetGuid() == Id(method) && P(m, "isReady").GetBoolean() && P(m, "partSourceVersion").GetInt64() == Version(part) && P(m, "revisionSourceVersion").GetInt64() == Version(revision)));
        revision = await h.Action(revisionPath, "release");
        Assert.Equal("Released", P(revision.Json, "status").GetString());
        part = await h.Get(partPath);
        await h.Poll(resolve, x => P(x, "isReady").GetBoolean());
        var selected = await h.Get(resolve);
        Assert.Equal(Id(method), P(P(selected.Json, "selected"), "id").GetGuid());
        await h.Poll($"/api/v1/manufacturing-methods/options?partId={Id(part)}&revisionId={Id(revision)}&siteId={Id(site)}", x => P(x, "items").EnumerateArray().Any(m => P(m, "id").GetGuid() == Id(method) && P(m, "isSelectable").GetBoolean()));
        await h.Poll(evidencePath, x => P(x, "items").EnumerateArray().Any(m => P(m, "isReady").GetBoolean() && P(m, "partSourceVersion").GetInt64() == Version(part) && P(m, "revisionSourceVersion").GetInt64() == Version(revision)));
        Assert.Equal(immutableMethod, P((await h.Get(methodPath)).Json, "releaseSnapshotJson").GetString());
        Assert.Equal(immutableBom, P((await h.Get(bomPath)).Json, "definition").GetRawText());
        await h.Send(HttpMethod.Put, revisionPath, new { revisionCode = "A", specification = "Tampered", effectiveFrom = date }, HttpStatusCode.UnprocessableEntity, revision.Tag);
        Assert.Equal("Two material pieces assembled to specification A", P((await h.Get(revisionPath)).Json, "specification").GetString());
        foreach (var path in new[] { "/api/v1/manufacturing/boms/metadata", "/api/v1/manufacturing/routings/metadata", "/api/v1/manufacturing-engineering/metadata", "/api/v1/standard-cost-versions/metadata" })
            await h.Get(path);
        var metadata = await h.Get("/api/v1/manufacturing-engineering/metadata");
        Assert.False(P(P(metadata.Json, "features"), "outputUomConversion").GetBoolean());
        // Revision release is not stock activation: missing finance/cost setup remains a real gate.
        await h.Send(HttpMethod.Post, partPath + "/activate", new { }, HttpStatusCode.UnprocessableEntity, part.Tag);
        Assert.Equal("Draft", P((await h.Get(partPath)).Json, "setupStatus").GetString());
        Assert.Equal("Succeeded", P((await h.Get(methodOperationPath)).Json, "status").GetString());
        await CostEstimateAndActivate(h, date, currency, unit, group, site, warehouse, part,
            componentPart, method, resource, resourceGroup, workCenter, operationId,
            immutableMethod, immutableBom, methodPath, bomPath, revisionPath);
    }

    // Extends the SAME owner-authored revision/BOM/routing/method journey. No contract JSON inputs
    // and no automatic promotion of a preview to standard cost: the Costing owner approves explicitly.
    private static async Task CostEstimateAndActivate(Journey h, DateOnly date, Response currency,
        Response unit, Response group, Response site, Response warehouse, Response part,
        Response material, Response method, Response resource, Response resourceGroup,
        Response workCenter, Guid operationId, string immutableMethod, string immutableBom,
        string methodPath, string bomPath, string revisionPath)
    {
        var partPath = $"/api/v1/inventory/parts/{Id(part)}";
        var materialPath = $"/api/v1/inventory/parts/{Id(material)}";
        part = await h.Get(partPath);
        material = await h.Get(materialPath);
        var sourceVersion = Version(part);
        var componentPolicy = await ApprovedPolicy(h, material, currency, date);
        var componentCost = await ApprovedCost(h, material, componentPolicy, currency, unit, date,
            "MATERIAL", 3m, 0m, 0m);
        var policy = await ApprovedPolicy(h, part, currency, date);
        var policyPath = $"/api/v1/part-costing-policies/{Id(policy)}";

        // A direct resource wins over its frozen group, which wins over the work center.
        // Each rate kind intentionally uses a different owner target to exercise all three tiers.
        var rates = new Dictionary<string, Response>();
        foreach (var spec in new[]
        {
            (Kind: "Labor", Target: "Resource", Id: Id(resource), Amount: 20m),
            (Kind: "Machine", Target: "ResourceGroup", Id: Id(resourceGroup), Amount: 8m),
            (Kind: "Overhead", Target: "WorkCenter", Id: Id(workCenter), Amount: 4m)
        })
        {
            var rateBody = new { targetKind = spec.Target, targetId = spec.Id, rateKind = spec.Kind,
                currencyId = Id(currency), amountPerHour = spec.Amount, effectiveFrom = date };
            await h.ObservePost("/api/v1/manufacturing-cost-rates/validate", rateBody,
                x => P(P(x, "validation"), "isReady").GetBoolean());
            var rate = await h.Create("/api/v1/manufacturing-cost-rates", rateBody);
            rate = await h.Action($"/api/v1/manufacturing-cost-rates/{Id(rate)}", "approve");
            Assert.Equal("Approved", P(rate.Json, "status").GetString());
            Assert.Equal(TestApplication.UserId, P(P(rate.Json, "approval"), "approvedBy").GetGuid());
            var choices = await h.Get($"/api/v1/manufacturing-cost-rates/options?targetKind={spec.Target}&targetId={spec.Id}&rateKind={spec.Kind}&currencyId={Id(currency)}&effectiveDate={date:yyyy-MM-dd}");
            Assert.Contains(P(choices.Json, "items").EnumerateArray(), x => P(x, "id").GetGuid() == Id(rate) && P(x, "isSelectable").GetBoolean());
            rates.Add(spec.Kind, rate);
        }
        // A less-specific Labor rate must not replace the direct-resource rate.
        var fallback = await h.Create("/api/v1/manufacturing-cost-rates", new { targetKind = "WorkCenter", targetId = Id(workCenter), rateKind = "Labor", currencyId = Id(currency), amountPerHour = 999m, effectiveFrom = date });
        await h.Action($"/api/v1/manufacturing-cost-rates/{Id(fallback)}", "approve");

        // Owner options prove approval, not delivery to Costing. An estimate can be ready
        // with only the 999 Labor fallback visible, before the direct 20 rate arrives.
        // Observe a stable delivery frontier twice in this isolated admin fixture so both
        // rates are projected before testing precedence and no late rate invalidates approval.
        await h.WaitForDelivery("Inventory.Costing");

        object Estimate(decimal quantity) => new { partId = Id(part), siteId = Id(site), warehouseId = Id(warehouse), effectiveDate = date, quantity, currencyId = Id(currency), releasedInputId = Id(method) };
        var estimate = await h.ObservePost("/api/v1/standard-cost-versions/estimate", Estimate(10m),
            x => P(P(x, "validation"), "isReady").GetBoolean());
        Assert.Equal(100m, P(estimate.Json, "total").GetDecimal());
        var lines = P(estimate.Json, "components").EnumerateArray().ToArray();
        Assert.Equal(4, lines.Length);
        var materialLine = Assert.Single(lines, x => P(x, "bucket").GetString() == "Material");
        Assert.Equal(Id(material), P(materialLine, "partId").GetGuid());
        Assert.Equal(20m, P(materialLine, "quantity").GetDecimal());
        Assert.Equal(3m, P(materialLine, "unitRate").GetDecimal());
        Assert.Equal(60m, P(materialLine, "value").GetDecimal());
        Assert.Equal(Version(componentCost), P(materialLine, "sourceVersion").GetInt64());
        foreach (var kind in new[] { "Labor", "Machine", "Overhead" })
        {
            var line = Assert.Single(lines, x => P(x, "rateKind").GetString() == kind);
            var rate = rates[kind];
            Assert.Equal(Id(rate), P(line, "rateId").GetGuid());
            Assert.Equal(Version(rate), P(line, "sourceVersion").GetInt64());
            Assert.Equal(operationId, P(line, "operationId").GetGuid());
            Assert.Equal(P(rate.Json, "targetKind").GetString(), P(line, "rateTargetKind").GetString());
            Assert.Equal(P(rate.Json, "targetId").GetGuid(), P(line, "rateTargetId").GetGuid());
            Assert.Equal(P(rate.Json, "amountPerHour").GetDecimal(), P(line, "unitRate").GetDecimal());
            Assert.Equal(1.25m, P(line, "quantity").GetDecimal()); // .25 setup + .1 * 10, NOT multiplied twice.
            Assert.NotEqual(JsonValueKind.Null, P(line, "observedAt").ValueKind);
        }
        var output = P(estimate.Json, "outputEvidence");
        var release = JsonDocument.Parse(immutableMethod).RootElement;
        Assert.Equal(Id(part), P(output, "partId").GetGuid());
        Assert.Equal(P(release, "partSourceVersion").GetInt64(), P(output, "partSourceVersion").GetInt64());
        Assert.Equal(Id(unit), P(output, "uomId").GetGuid());
        Assert.Equal(1m, P(output, "baseQuantity").GetDecimal());
        Assert.Equal(1m, P(output, "toPartBaseFactor").GetDecimal());
        Assert.True(P(output, "requiredUomVersion").GetInt64() > 0);
        Assert.Equal(Version(unit), P(output, "observedUomVersion").GetInt64());
        Assert.NotEqual(JsonValueKind.Null, P(output, "uomObservedAt").ValueKind);
        Assert.Equal("Observed", P(P(estimate.Json, "manufacturingReference"), "status").GetString());
        Assert.Equal(P(release, "version").GetInt64(), P(P(estimate.Json, "manufacturingReference"), "sourceVersion").GetInt64());
        Assert.Equal(Id(policy), P(P(P(estimate.Json, "policy"), "policy"), "id").GetGuid());
        var smaller = await h.Send(HttpMethod.Post, "/api/v1/standard-cost-versions/estimate", Estimate(2m), HttpStatusCode.OK);
        Assert.True(P(P(smaller.Json, "validation"), "isReady").GetBoolean(), smaller.Json.GetRawText());
        Assert.Equal(26.4m, P(smaller.Json, "total").GetDecimal()); // .45h * (20+8+4) + 4 pieces * 3.
        Assert.Empty(P((await h.Get($"/api/v1/standard-cost-versions?partId={Id(part)}")).Json, "items").EnumerateArray());
        Assert.Equal(immutableMethod, P((await h.Get(methodPath)).Json, "releaseSnapshotJson").GetString());
        Assert.Equal(immutableBom, P((await h.Get(bomPath)).Json, "definition").GetRawText());
        Assert.Equal(sourceVersion, Version(await h.Get(partPath))); // Preview never writes its input owners.
        var cost = await ApprovedCost(h, part, policy, currency, unit, date, "ESTIMATE-ACCEPTED",
            P(materialLine, "value").GetDecimal() / 10m,
            lines.Where(x => P(x, "bucket").GetString() == "Labor").Sum(x => P(x, "value").GetDecimal()) / 10m,
            lines.Where(x => P(x, "bucket").GetString() == "Overhead").Sum(x => P(x, "value").GetDecimal()) / 10m);
        Assert.Equal(10m, P(cost.Json, "totalCost").GetDecimal());
        // Recompute actual approved-cost readiness after the observed projection frontier.
        // This owner command preserves policy/cost identity versions; it is not a test-ready hook.
        policy = await h.Action(policyPath, "revalidate");
        Assert.True(P(P(policy.Json, "validation"), "isReady").GetBoolean(), policy.Json.GetRawText());
        Assert.Equal(sourceVersion, P(P(policy.Json, "partReference"), "sourceVersion").GetInt64());

        // RequiredRoles + StandardCosting variance additions: all mappings are real eligible owner accounts.
        var accounts = new Dictionary<string, Response>();
        var mappings = new List<object>();
        foreach (var spec in new[]
        {
            (Role: "InventoryAsset", Category: "Asset", Side: "Debit"),
            (Role: "CostOfGoodsSold", Category: "Expense", Side: "Debit"),
            (Role: "SalesRevenue", Category: "Revenue", Side: "Credit"),
            (Role: "PurchaseAccrual", Category: "Liability", Side: "Credit"),
            (Role: "PurchasePriceVariance", Category: "Expense", Side: "Debit"),
            (Role: "WIP", Category: "Asset", Side: "Debit"),
            (Role: "MaterialAbsorption", Category: "Expense", Side: "Credit"),
            (Role: "LaborAbsorption", Category: "Expense", Side: "Credit"),
            (Role: "OverheadAbsorption", Category: "Expense", Side: "Credit"),
            (Role: "ManufacturingVariance", Category: "Expense", Side: "Debit")
        })
        {
            var type = await h.Create("/api/v1/finance/account-types", new { code = spec.Role, name = spec.Role, category = spec.Category, normalBalance = spec.Side });
            var account = await h.Create("/api/v1/finance/gl-accounts", new { code = spec.Role, name = spec.Role, accountTypeId = Id(type), permittedRoles = new[] { spec.Role } });
            await h.Poll($"/api/v1/finance/gl-accounts/options?role={spec.Role}&effectiveDate={date:yyyy-MM-dd}", x => P(x, "items").EnumerateArray().Any(a => P(a, "id").GetGuid() == Id(account) && P(a, "isEligible").GetBoolean()));
            accounts.Add(spec.Role, account);
            mappings.Add(new { role = spec.Role, mode = "Override", accountId = Id(account), requiredAccountVersion = Version(account) });
        }
        await h.ObservePost("/api/v1/finance/accounting-resolution/preview", new { partId = Id(part), siteId = Id(site), warehouseId = Id(warehouse), effectiveDate = date, draftOverrides = mappings }, x => P(P(x, "resolution"), "isReady").GetBoolean());
        var profile = await h.Create("/api/v1/finance/posting-profiles", new { code = "MANUFACTURED", name = "Manufactured standard-cost accounts", mappings });
        profile = await h.Action($"/api/v1/finance/posting-profiles/{Id(profile)}", "release");
        await h.Create("/api/v1/finance/accounting-assignments", new { targetKind = "ItemGroup", targetId = Id(group), profileId = Id(profile), profileVersion = Version(profile), effectiveFrom = date });
        var financePath = $"/api/v1/finance/parts/{Id(part)}/accounting-readiness?effectiveDate={date:yyyy-MM-dd}";
        var finance = await h.Poll(financePath, x => P(x, "isReady").GetBoolean() && P(x, "partSourceVersion").GetInt64() == sourceVersion);
        foreach (var role in accounts.Keys)
        {
            var actual = Assert.Single(P(finance.Json, "roles").EnumerateArray(), x => P(x, "role").GetString() == role);
            Assert.Equal(Id(accounts[role]), P(actual, "accountId").GetGuid());
            Assert.True(P(actual, "isEligible").GetBoolean());
            Assert.Contains(P(actual, "trace").EnumerateArray(), x => P(x, "kind").GetString() == "ItemGroup" && P(x, "id").GetGuid() == Id(group) && P(x, "profileVersion").GetInt64() == Version(profile));
        }
        var capturePath = $"/api/v1/finance/parts/{Id(part)}/accounting-readiness/validate";
        await h.ObservePost(capturePath, new { effectiveDate = date }, x => P(x, "isReady").GetBoolean() && P(x, "partSourceVersion").GetInt64() == sourceVersion);
        part = await h.Poll(partPath, x => P(P(x, "validation"), "isReady").GetBoolean());
        Assert.Equal(sourceVersion, Version(part));
        Assert.Equal("None", P(part.Json, "serialTracking").GetString());
        Assert.Equal("None", P(part.Json, "lotTracking").GetString());
        var active = await h.Action(partPath, "activate");
        Assert.Equal("Active", P(active.Json, "setupStatus").GetString());
        Assert.Equal(sourceVersion + 1, Version(active));
        policy = await h.Poll(policyPath, x => P(P(x, "partReference"), "sourceVersion").GetInt64() == Version(active));
        var revalidated = await h.Action(policyPath, "revalidate");
        Assert.Equal(Version(policy), Version(revalidated));
        await h.Poll(financePath, x => P(x, "isReady").GetBoolean() && P(x, "partSourceVersion").GetInt64() == Version(active));
        await h.ObservePost(capturePath, new { effectiveDate = date }, x => P(x, "isReady").GetBoolean() && P(x, "partSourceVersion").GetInt64() == Version(active));
        part = await h.Poll(partPath, x => P(P(x, "validation"), "isReady").GetBoolean());
        foreach (var kind in new[] { "Accounting", "Costing" })
        {
            var evidence = Assert.Single(P(part.Json, "evidence").EnumerateArray(), x => P(x, "kind").GetString() == kind);
            Assert.True(P(evidence, "isReady").GetBoolean());
            Assert.Equal(Version(active), P(evidence, "partSourceVersion").GetInt64());
        }
        await h.Poll($"/api/v1/inventory/parts/options?ids={Id(part)}", x => P(x, "items").EnumerateArray().Any(p => P(p, "id").GetGuid() == Id(part) && P(p, "isSelectable").GetBoolean()));
        var effective = await h.Get($"/api/v1/standard-cost-versions/effective?partId={Id(part)}&effectiveDate={date:yyyy-MM-dd}");
        Assert.True(P(P(effective.Json, "validation"), "isReady").GetBoolean(), effective.Json.GetRawText());
        Assert.Equal(Id(cost), P(P(effective.Json, "cost"), "id").GetGuid());
        Assert.Equal(Version(cost), P(P(effective.Json, "cost"), "version").GetInt64());
        Assert.Equal(sourceVersion, P(P(P(effective.Json, "cost"), "values"), "partSourceVersion").GetInt64());
        Assert.Equal(immutableMethod, P((await h.Get(methodPath)).Json, "releaseSnapshotJson").GetString());
        Assert.Equal(immutableBom, P((await h.Get(bomPath)).Json, "definition").GetRawText());
        Assert.Equal("Released", P((await h.Get(revisionPath)).Json, "status").GetString());
        var activeEstimate = await h.Send(HttpMethod.Post, "/api/v1/standard-cost-versions/estimate", Estimate(10m), HttpStatusCode.OK);
        Assert.True(P(P(activeEstimate.Json, "validation"), "isReady").GetBoolean(), activeEstimate.Json.GetRawText());
        Assert.Equal(100m, P(activeEstimate.Json, "total").GetDecimal());
        foreach (var rate in rates.Values)
            Assert.Equal(Version(rate), Version(await h.Get($"/api/v1/manufacturing-cost-rates/{Id(rate)}")));
    }

    private static async Task<Response> ApprovedPolicy(Journey h, Response part, Response currency, DateOnly date)
    {
        var values = new { partId = Id(part), partSourceVersion = Version(part), mode = "Override", costingMethod = "StandardCosting", currencyId = Id(currency), effectiveFrom = date };
        await h.Ready("/api/v1/part-costing-policies/validate", values);
        var policy = await h.Create("/api/v1/part-costing-policies", new { values });
        return await h.Action($"/api/v1/part-costing-policies/{Id(policy)}", "approve");
    }

    private static async Task<Response> ApprovedCost(Journey h, Response part, Response policy,
        Response currency, Response unit, DateOnly date, string versionCode, decimal materialCost,
        decimal laborCost, decimal overheadCost)
    {
        var values = new { partId = Id(part), policyId = Id(policy), policyVersion = Version(policy), partSourceVersion = Version(part), versionCode,
            currencyId = Id(currency), baseUomId = Id(unit), effectiveFrom = date, materialCost, laborCost, overheadCost,
            subcontractCost = 0m, freightCost = 0m, otherCost = 0m, versionType = "Current" };
        await h.Ready("/api/v1/standard-cost-versions/validate", values);
        var cost = await h.Create("/api/v1/standard-cost-versions", new { values });
        return await h.Action($"/api/v1/standard-cost-versions/{Id(cost)}", "approve");
    }

    private static async Task AssertBomRejected(Journey h, string bomPath, string code)
    {
        var current = await h.Get(bomPath);
        var operation = await h.Send(HttpMethod.Post, bomPath + "/release", new { }, HttpStatusCode.Accepted, current.Tag);
        var durable = await h.Operation(P(operation.Json, "statusUrl").GetString()!, "Rejected");
        var issues = JsonDocument.Parse(P(durable.Json, "issuesJson").GetString()!).RootElement;
        Assert.Contains(issues.EnumerateArray(), x => P(x, "code").GetString() == code);
        Assert.Equal("Draft", P((await h.Get(bomPath)).Json, "status").GetString());
    }

    private static Guid Id(Response r) => P(r.Json, "id").GetGuid();
    private static long Version(Response r) => P(r.Json, "version").GetInt64();
    private static JsonElement P(JsonElement json, string name) => json.EnumerateObject().Single(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    private sealed record Response(JsonElement Json, string? Tag, string? Location);

    private sealed class Journey(HttpClient client)
    {
        internal Task<Response> Get(string path) => Send(HttpMethod.Get, path, null, HttpStatusCode.OK);
        internal Task<Response> Create(string path, object body, string? tag = null) => Send(HttpMethod.Post, path, body, HttpStatusCode.Created, tag);
        internal async Task<Response> Change(HttpMethod verb, string path, object? body, string aggregate)
        {
            var current = await Get(aggregate);
            Assert.NotNull(current.Tag);
            return await Send(verb, path, body, HttpStatusCode.OK, current.Tag);
        }
        internal async Task<Response> Action(string aggregate, string action, HttpStatusCode status = HttpStatusCode.OK)
        {
            var current = await Get(aggregate);
            Assert.NotNull(current.Tag);
            return await Send(HttpMethod.Post, aggregate + "/" + action, new { }, status, current.Tag);
        }
        internal async Task<Response> Send(HttpMethod verb, string path, object? body, HttpStatusCode expected, string? tag = null, string? key = null)
        {
            using var response = await HttpJourneyTests.Request(client, verb, path, body,
                verb == HttpMethod.Get ? null : key ?? Guid.NewGuid().ToString("N"), tag);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{verb} {path}: expected {(int)expected}, actual {(int)response.StatusCode}; {text}");
            return new(JsonDocument.Parse(text).RootElement.Clone(), response.Headers.ETag?.Tag, response.Headers.Location?.ToString());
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
                await Task.Delay(100); // Conditional backoff only after an HTTP observation is not yet ready.
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"HTTP projection did not become ready within 30s: {path}; {last.Json.GetRawText()}");
            return last;
        }
        internal Task<Response> WaitForDelivery(string requiredConsumer)
        {
            long? drainedHead = null;
            return Poll("/api/v1/setup/messaging/status?systemWide=true", x =>
            {
                var system = P(x, "system");
                var counts = P(x, "counts");
                var head = P(system, "eventLogHead").GetInt64();
                var consumers = P(system, "consumers").EnumerateArray().ToArray();
                var drained = !P(x, "hasMore").GetBoolean() && !P(system, "consumersTruncated").GetBoolean()
                    && P(counts, "pending").GetInt32() == 0 && P(counts, "deadLetter").GetInt32() == 0
                    && P(counts, "leased").GetInt32() == 0
                    && consumers.Any(c => P(c, "consumerName").GetString() == requiredConsumer)
                    && consumers.All(c => P(c, "watermark").GetInt64() >= head);
                var converged = drained && drainedHead == head;
                drainedHead = drained ? head : null;
                return converged;
            });
        }
        internal async Task<Response> CreateWhenReferenceReady(string path, object body)
        {
            var clock = Stopwatch.StartNew();
            string text;
            do
            {
                using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path, body, Guid.NewGuid().ToString("N"));
                text = await response.Content.ReadAsStringAsync();
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    using var json = JsonDocument.Parse(text);
                    return new(json.RootElement.Clone(), response.Headers.ETag?.Tag, response.Headers.Location?.ToString());
                }
                Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity && text.Contains("ReferenceNotReady", StringComparison.Ordinal), $"POST {path}: {(int)response.StatusCode}; {text}");
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Owner prerequisites did not become ready within 30s: POST {path}; {text}");
            throw new InvalidOperationException("Unreachable after assertion failure.");
        }
        internal async Task<Response> ObservePost(string path, object body, Func<JsonElement, bool> condition)
        {
            var clock = Stopwatch.StartNew();
            Response last;
            do
            {
                last = await Send(HttpMethod.Post, path, body, HttpStatusCode.OK);
                if (condition(last.Json)) return last;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Owner observation did not become ready within 30s: POST {path}; {last.Json.GetRawText()}");
            return last;
        }
        internal async Task Ready(string validationPath, object? body = null)
        {
            var clock = Stopwatch.StartNew();
            Response last;
            do
            {
                last = await Send(HttpMethod.Post, validationPath, body ?? new { }, HttpStatusCode.OK);
                if (P(last.Json, "isReady").GetBoolean()) return;
                if (clock.Elapsed >= TimeSpan.FromSeconds(30)) break;
                await Task.Delay(100);
            } while (clock.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Fail($"Owner release validation did not become ready within 30s: {validationPath}; {last.Json.GetRawText()}");
        }
        internal Task<Response> WaitReferences(string path, Guid id) => Poll(path, x => P(x, "items").EnumerateArray().Any(r => P(r, "id").GetGuid() == id));
        internal async Task<Response> Operation(string path, string expected)
        {
            var result = await Poll(path, x => P(x, "status").GetString() is "Succeeded" or "Rejected" or "Failed" or "TimedOut");
            Assert.True(P(result.Json, "status").GetString() == expected, $"Durable operation {path}: {result.Json.GetRawText()}");
            return result;
        }
    }
}
