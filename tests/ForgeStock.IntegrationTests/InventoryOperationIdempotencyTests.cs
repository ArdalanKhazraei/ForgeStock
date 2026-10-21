using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryOperationIdempotencyTests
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
    public async Task RepeatedReference_IsNotAnIdempotencyKey()
    {
        var product = new Product(
            "IDEMPOTENCY-001",
            "Idempotency Test Product");

        var warehouse = new Warehouse(
            "IDEMPOTENCY-WH",
            "Idempotency Test Warehouse");

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);

            await seedDb.SaveChangesAsync();
        }

        const string reference = "REUSED-BUSINESS-REFERENCE";

        await using (var operationDb = _database.CreateDbContext())
        {
            var store = new EfInventoryOperationStore(operationDb);
            var service = new InventoryOperationService(store);

            var firstResult = await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    3m,
                    reference));

            var secondResult = await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    3m,
                    reference));

            Assert.True(firstResult.IsSuccess);
            Assert.True(secondResult.IsSuccess);

            Assert.NotEqual(
                firstResult.Value!.OperationId,
                secondResult.Value!.OperationId);
        }

        await using var verifyDb = _database.CreateDbContext();

        var persistedBalance =
            await verifyDb.InventoryBalances
                .AsNoTracking()
                .SingleAsync(
                    item => item.ProductId == product.Id
                         && item.WarehouseId == warehouse.Id);

        var movements =
            await verifyDb.StockMovements
                .AsNoTracking()
                .Where(movement => movement.Reference == reference)
                .ToListAsync();

        Assert.Equal(6m, persistedBalance.OnHandQuantity);
        Assert.Equal(2, movements.Count);
    }
}