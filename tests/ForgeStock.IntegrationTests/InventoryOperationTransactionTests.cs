
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryOperationTransactionTests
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
    public async Task ExecuteInTransactionAsync_WhenOperationFailsAfterSave_RollsBackAllChanges()
    {
        var product = new Product("ROLLBACK-001", "Rollback Test");
        var warehouse = new Warehouse("ROLLBACK-WH", "Rollback Warehouse");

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

        await using (var operationDb = _database.CreateDbContext())
        {
            var store = new EfInventoryOperationStore(operationDb);

            await Assert.ThrowsAsync<InvalidOperationException>(
                async () =>
                {
                    await store.ExecuteInTransactionAsync<int>(
                        async (session, cancellationToken) =>
                        {
                            var trackedBalance =
                                await session.GetBalanceAsync(
                                    product.Id,
                                    warehouse.Id,
                                    cancellationToken);

                            Assert.NotNull(trackedBalance);

                            trackedBalance.ShipStock(2m);

                            session.AddMovement(
                                new StockMovement(
                                    product.Id,
                                    warehouse.Id,
                                    StockMovementType.Shipment,
                                    -2m,
                                    "ROLLBACK-TEST",
                                    Guid.NewGuid()));

                            await session.SaveChangesAsync(
                                cancellationToken);

                            // Simulate a failure after database writes
                            // have been issued but before commit.
                            throw new InvalidOperationException(
                                "Simulated failure after SaveChanges.");
                        },
                        CancellationToken.None);
                });
        }

        // Use a fresh context to verify persisted database state.
        await using var verifyDb = _database.CreateDbContext();

        var persistedBalance =
            await verifyDb.InventoryBalances
                .AsNoTracking()
                .SingleAsync(
                    x => x.ProductId == product.Id
                      && x.WarehouseId == warehouse.Id);

        var movementCount =
            await verifyDb.StockMovements
                .CountAsync(
                    x => x.Reference == "ROLLBACK-TEST");

        Assert.Equal(10m, persistedBalance.OnHandQuantity);
        Assert.Equal(0, movementCount);
    }
}
