
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryBalanceReportPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListAsync_ReturnsJoinedBalanceDataWithFiltersAndPagination()
    {
        var product = new Product(
            "REPORT-001",
            "Report product");

        var firstWarehouse = new Warehouse(
            "REPORT-WH-01",
            "First warehouse");

        var secondWarehouse = new Warehouse(
            "REPORT-WH-02",
            "Second warehouse");

        var firstBalance = new InventoryBalance(
            product.Id,
            firstWarehouse.Id);

        firstBalance.ReceiveStock(12m);
        firstBalance.ReserveStock(5m);

        var secondBalance = new InventoryBalance(
            product.Id,
            secondWarehouse.Id);

        secondBalance.ReceiveStock(4m);
        secondBalance.ReserveStock(1m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.AddRange(
                firstWarehouse,
                secondWarehouse);
            seedDb.InventoryBalances.AddRange(
                firstBalance,
                secondBalance);

            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();

        var store = new EfInventoryBalanceReportReadStore(queryDb);

        var result = await store.ListAsync(
            new InventoryBalanceReportFilter(
                ProductId: product.Id,
                WarehouseId: null,
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(1, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(1, result.TotalPages);
        Assert.Equal(2, result.Items.Count);

        var first = Assert.Single(
            result.Items, item =>
                item.WarehouseId == firstWarehouse.Id);

        Assert.Equal("REPORT-001", first.ProductSku);
        Assert.Equal("Report product", first.ProductName);
        Assert.Equal("REPORT-WH-01", first.WarehouseCode);
        Assert.Equal("First warehouse", first.WarehouseName);
        Assert.Equal(12m, first.OnHandQuantity);
        Assert.Equal(5m, first.ReservedQuantity);
        Assert.Equal(7m, first.AvailableQuantity);

        var secondPage = await store.ListAsync(
            new InventoryBalanceReportFilter(
                ProductId: product.Id,
                WarehouseId: null,
                Page: 2,
                PageSize: 1),
            CancellationToken.None);

        Assert.Equal(2, secondPage.TotalCount);
        Assert.Single(secondPage.Items);
        Assert.Equal(2, secondPage.Page);
        Assert.Equal(1, secondPage.PageSize);
        Assert.Equal(2, secondPage.TotalPages);
        Assert.Equal(
            secondWarehouse.Id,
            secondPage.Items[0].WarehouseId);
        Assert.Equal(3m, secondPage.Items[0].AvailableQuantity);
    }
}
