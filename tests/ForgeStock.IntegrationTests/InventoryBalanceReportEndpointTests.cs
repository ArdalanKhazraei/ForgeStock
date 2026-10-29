
namespace ForgeStock.IntegrationTests;

public sealed class InventoryBalanceReportEndpointTests
{
    [Fact]
    public async Task GetInventoryBalances_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/balances");

        Assert.Equal(
            System.Net.HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
