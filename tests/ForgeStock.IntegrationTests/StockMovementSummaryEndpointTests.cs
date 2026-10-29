namespace ForgeStock.IntegrationTests;

public sealed class StockMovementSummaryEndpointTests
{
    [Fact]
    public async Task GetSummary_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/reports/movements/summary" +
            "?fromUtc=2026-10-01T00:00:00Z" +
            "&toUtc=2026-10-26T23:59:59Z");

        Assert.Equal(
            System.Net.HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
