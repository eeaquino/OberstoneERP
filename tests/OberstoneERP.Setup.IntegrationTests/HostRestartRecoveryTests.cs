using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class HostRestartRecoveryTests
{
    [Fact]
    public async Task CommittedOutboxSurvivesActualHostRecreationAndHydratesRealOwnerProjections()
    {
        var databaseId = Guid.NewGuid();
        await using var keeper = new SqliteConnection($"Data Source=SetupTest-{databaseId:N};Mode=Memory;Cache=Shared");
        await keeper.OpenAsync();
        Guid currencyId;
        Guid uomId;
        await using (var first = new TestApplication(databaseId))
        {
            using var client = Client(first);
            // Stop the actual transport before publishing. The business API still commits its actual
            // package outbox row; no fake source event/projection row or direct business seed is used.
            foreach (var service in first.Services.GetServices<IHostedService>().Where(s => s.GetType().Name == "OutboxRelayWorker"))
                await service.StopAsync(CancellationToken.None);
            using var tenant = await HttpJourneyTests.Request(client, HttpMethod.Post, "/api/v1/tenants",
                new { code = "RESTART", name = "Recovery tenant", timeZoneId = "UTC", locale = "en-US" }, "restart-tenant");
            Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
            using var currency = await HttpJourneyTests.Request(client, HttpMethod.Post, "/api/v1/currencies",
                new { code = "USD", name = "Recovery dollar", symbol = "$", decimalPlaces = 2 }, "restart-currency");
            Assert.Equal(HttpStatusCode.Created, currency.StatusCode);
            using var json = JsonDocument.Parse(await currency.Content.ReadAsStringAsync());
            currencyId = Property(json.RootElement, "id").GetGuid();
            using var company = await HttpJourneyTests.Request(client, HttpMethod.Post, "/api/v1/companies",
                new { code = "RECOVERY", name = "Recovery company", defaultCurrencyId = currencyId }, "restart-company");
            Assert.Equal(HttpStatusCode.Created, company.StatusCode);
            using var uom = await HttpJourneyTests.Request(client, HttpMethod.Post, "/api/v1/uoms",
                new { code = "EA", name = "Recovery each", symbol = "ea", uomClass = "Quantity", decimalPlaces = 0 }, "restart-uom");
            Assert.Equal(HttpStatusCode.Created, uom.StatusCode);
            using var uomJson = JsonDocument.Parse(await uom.Content.ReadAsStringAsync());
            uomId = Property(uomJson.RootElement, "id").GetGuid();
        }
        // The first host/service provider and all of its handler scopes are disposed. Only the test
        // database keeper remains. The new real host initializes catch-up and relay against the same store.
        await using var second = new TestApplication(databaseId);
        using var recovered = Client(second);
        using var supplier = await HttpJourneyTests.Request(recovered, HttpMethod.Post, "/api/v1/suppliers",
            new { code = "RECOVERY", name = "Recovered supplier" }, "restart-supplier");
        Assert.Equal(HttpStatusCode.Created, supplier.StatusCode);
        using var supplierJson = JsonDocument.Parse(await supplier.Content.ReadAsStringAsync());
        var supplierId = Property(supplierJson.RootElement, "id").GetGuid();
        await ApproveWhenReferencesReady(recovered, "/api/v1/suppliers/" + supplierId);
        using var offering = await HttpJourneyTests.Request(recovered, HttpMethod.Post, "/api/v1/supplier-services",
            new { code = "RECOVERED", name = "Recovered offering", supplierId, serviceType = "PurchasedService", currencyId,
                serviceUomId = uomId, unitPrice = 12.5m, effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd") }, "restart-service");
        Assert.Equal(HttpStatusCode.Created, offering.StatusCode);
        using var offeringJson = JsonDocument.Parse(await offering.Content.ReadAsStringAsync());
        var offeringId = Property(offeringJson.RootElement, "id").GetGuid();
        // Approval requires real owner Company/Currency/UOM projections delivered after restart.
        await ApproveWhenReferencesReady(recovered, "/api/v1/supplier-services/" + offeringId);
        using var companyRead = await HttpJourneyTests.Request(recovered, HttpMethod.Get,
            $"/api/v1/companies/{TestApplication.CompanyId}", null);
        Assert.Equal(HttpStatusCode.OK, companyRead.StatusCode);
    }

    private static async Task ApproveWhenReferencesReady(HttpClient client, string path)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        for (var attempt = 0; ; attempt++)
        {
            deadline.Token.ThrowIfCancellationRequested();
            using var response = await HttpJourneyTests.Request(client, HttpMethod.Post, path + "/approve", null,
                "restart-approve-" + path + "-" + attempt, "\"1\"");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
                Assert.Equal("Approved", Property(json.RootElement, "status").GetString());
                return;
            }
            var body = await response.Content.ReadAsStringAsync(deadline.Token);
            Assert.True(response.StatusCode == (HttpStatusCode)422 && body.Contains("Reference", StringComparison.OrdinalIgnoreCase),
                $"Unexpected approval failure {(int)response.StatusCode}: {body}");
            await Task.Delay(50, deadline.Token);
        }
    }

    private static HttpClient Client(TestApplication application) => application.CreateClient(new WebApplicationFactoryClientOptions
        { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    private static JsonElement Property(JsonElement element, string name) => element.EnumerateObject()
        .Single(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
}
