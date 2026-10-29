using System.Net;

namespace ForgeStock.IntegrationTests;

public sealed class StockTransferSummaryEndpointTests
{
    [Fact]
    public async Task GetSummary_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/reports/transfers/summary"
            + "?fromUtc=2026-10-01T00:00:00Z"
            + "&toUtc=2026-10-26T23:59:59Z");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
