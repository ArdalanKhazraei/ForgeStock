using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryInsufficientStockTests
    : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ShipAsync_WhenQuantityExceedsAvailableStock_DoesNotPersistChanges()
    {
        var product = new Product(
            "INSUFFICIENT-001",
            "Insufficient Stock Test Product");

        var warehouse = new Warehouse(
            "INSUFFICIENT-WH",
            "Insufficient Stock Test Warehouse");

        var balance = new InventoryBalance(
            product.Id,
            warehouse.Id);

        balance.ReceiveStock(5m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);
            seedDb.InventoryBalances.Add(balance);

            await seedDb.SaveChangesAsync();
        }

        await using (var operationDb = _database.CreateDbContext())
        {
            var store = new EfInventoryOperationStore(operationDb);
            var service = new InventoryOperationService(store);

            var result = await service.ShipAsync(
                new ShipStockInput(
                    product.Id,
                    warehouse.Id,
                    6m,
                    "INSUFFICIENT-STOCK-TEST"));

            Assert.False(result.IsSuccess);
            Assert.Equal(UseCaseStatus.Invalid, result.Status);
        }

        await using var verifyDb = _database.CreateDbContext();

        var persistedBalance =
            await verifyDb.InventoryBalances
                .AsNoTracking()
                .SingleAsync(
                    item => item.ProductId == product.Id
                         && item.WarehouseId == warehouse.Id);

        var movementCount =
            await verifyDb.StockMovements.CountAsync(
                movement =>
                    movement.Reference == "INSUFFICIENT-STOCK-TEST");

        Assert.Equal(5m, persistedBalance.OnHandQuantity);
        Assert.Equal(0, movementCount);
    }
}
