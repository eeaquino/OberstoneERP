using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class OpenApiContractTests
{
    [Fact]
    public async Task AuthenticatedDocumentContainsRealOwnerRoutesAndRequestSchemas()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        using var unauthorized = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using var response = await HttpJourneyTests.Request(client, HttpMethod.Get, "/openapi/v1.json", null);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"OpenAPI returned {(int)response.StatusCode}: {body}");
        using var document = JsonDocument.Parse(body);
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.EnumerateObject().Count() >= 100, "The document must describe actual owning endpoints, not a placeholder.");
        foreach (var route in new[] { "/api/v1/tenants", "/api/v1/inventory/parts", "/api/v1/part-costing-policies", "/api/v1/manufacturing-cost-rates", "/api/v1/setup/messaging/status" })
            Assert.True(paths.TryGetProperty(route, out _), $"Owning route omitted: {route}");
        var create = paths.GetProperty("/api/v1/inventory/parts").GetProperty("post");
        Assert.True(create.TryGetProperty("requestBody", out var request), "Part create must expose its writable request contract.");
        Assert.True(request.GetProperty("content").EnumerateObject().Any(), "Part request content/schema is missing.");
        Assert.True(document.RootElement.TryGetProperty("components", out var components));
        Assert.True(components.TryGetProperty("schemas", out var schemas) && schemas.EnumerateObject().Any(), "Owner DTO schemas are missing.");
    }
}
