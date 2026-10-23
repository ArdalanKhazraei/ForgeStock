using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryBalanceReadPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAsync_ReturnsPersistedBalanceForProductAndWarehouse()
    {
        var product = new Product("BAL-READ-001", "Balance Read Product");
        var warehouse = new Warehouse("BAL-READ-WH", "Balance Read Warehouse");
        var balance = new InventoryBalance(product.Id, warehouse.Id);
        balance.ReceiveStock(12m);
        balance.ReserveStock(5m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);
            seedDb.InventoryBalances.Add(balance);
            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();
        var store = new EfInventoryBalanceReadStore(queryDb);

        var result = await store.GetAsync(
            product.Id,
            warehouse.Id,
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(12m, result.OnHandQuantity);
        Assert.Equal(5m, result.ReservedQuantity);
        Assert.Equal(7m, result.AvailableQuantity);
        Assert.Equal(EntityState.Detached, queryDb.Entry(result).State);
    }

    [Fact]
    public async Task GetAsync_WhenPairDoesNotExist_ReturnsNull()
    {
        await using var queryDb = _database.CreateDbContext();
        var store = new EfInventoryBalanceReadStore(queryDb);

        var result = await store.GetAsync(
            Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        Assert.Null(result);
    }
}
