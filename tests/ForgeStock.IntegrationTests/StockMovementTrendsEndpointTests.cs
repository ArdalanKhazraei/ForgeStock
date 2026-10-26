
namespace ForgeStock.IntegrationTests;

public sealed class StockMovementTrendsEndpointTests
{
    [Fact]
    public async Task GetTrends_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/reports/movements/trends" +
            "?fromUtc=2026-10-01T00:00:00Z" +
            "&toUtc=2026-10-04T00:00:00Z");

        Assert.Equal(
            System.Net.HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
