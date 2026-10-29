using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryOperationAtomicityTests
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
    public async Task ExecuteInTransactionAsync_WhenSaveChangesFails_RollsBackChanges()
    {
        var product = new Product(
            "ATOMICITY-001",
            "Atomicity Test Product");

        var warehouse = new Warehouse(
            "ATOMICITY-WH",
            "Atomicity Test Warehouse");

        var balance = new InventoryBalance(
            product.Id,
            warehouse.Id);

        balance.ReceiveStock(10m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);
            seedDb.InventoryBalances.Add(balance);

            await seedDb.SaveChangesAsync();
        }

        var missingProductId = Guid.NewGuid();
        const string reference = "ATOMICITY-FK-FAILURE";

        await using (var operationDb = _database.CreateDbContext())
        {
            var store = new EfInventoryOperationStore(operationDb);

            await Assert.ThrowsAsync<DbUpdateException>(
                async () =>
                {
                    await store.ExecuteInTransactionAsync<bool>(
                        async (session, cancellationToken) =>
                        {
                            var currentBalance =
                                await session.GetBalanceAsync(
                                    product.Id,
                                    warehouse.Id,
                                    cancellationToken);

                            Assert.NotNull(currentBalance);

                            currentBalance.ShipStock(2m);

                            // The product does not exist. Saving this
                            // movement should violate the database FK.
                            session.AddMovement(
                                new StockMovement(
                                    missingProductId,
                                    warehouse.Id,
                                    StockMovementType.Shipment,
                                    -2m,
                                    reference,
                                    Guid.NewGuid()));

                            await session.SaveChangesAsync(
                                cancellationToken);

                            return true;
                        },
                        CancellationToken.None);
                });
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
                movement => movement.Reference == reference);

        Assert.Equal(10m, persistedBalance.OnHandQuantity);
        Assert.Equal(0, movementCount);
    }
}
