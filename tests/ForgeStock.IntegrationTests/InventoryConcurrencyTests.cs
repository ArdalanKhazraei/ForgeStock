using ForgeStock.Domain.Entities;
using ForgeStock.Application.Inventory;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryConcurrencyTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ConcurrentShipments_DoNotLoseAnInventoryUpdate()
    {
        var product = new Product(
            "CONCURRENCY-001",
            "Concurrency Test Product");

        var warehouse = new Warehouse(
            "CONCURRENCY-WH",
            "Concurrency Test Warehouse");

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

        var bothReadBalance = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var readersReady = 0;

        async Task<bool> AttemptShipmentAsync(Guid operationId)
        {
            await using var db = _database.CreateDbContext();

            var store = new EfInventoryOperationStore(db);

            try
            {
                await store.ExecuteInTransactionAsync(
                    async (session, cancellationToken) =>
                    {
                        var currentBalance =
                            await session.GetBalanceAsync(
                                product.Id,
                                warehouse.Id,
                                cancellationToken);

                        Assert.NotNull(currentBalance);

                        if (Interlocked.Increment(ref readersReady) == 2)
                        {
                            bothReadBalance.TrySetResult(true);
                        }

                        await bothReadBalance.Task.WaitAsync(
                            cancellationToken);

                        currentBalance.ShipStock(7m);

                        session.AddMovement(
                            new StockMovement(
                                product.Id,
                                warehouse.Id,
                                StockMovementType.Shipment,
                                -7m,
                                $"CONCURRENCY-{operationId:N}",
                                operationId));

                        await session.SaveChangesAsync(
                            cancellationToken);

                        return true;
                    },
                    CancellationToken.None);

                return true;
            }
            catch (InventoryConcurrencyException)
            {
                // Infrastructure translates EF Core's concurrency exception
                // into an application-level inventory conflict.
                return false;
            }
        }

        var results = await Task.WhenAll(
            AttemptShipmentAsync(Guid.NewGuid()),
            AttemptShipmentAsync(Guid.NewGuid()));

        Assert.Equal(1, results.Count(succeeded => succeeded));
        Assert.Equal(1, results.Count(succeeded => !succeeded));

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
                    movement.ProductId == product.Id
                    && movement.WarehouseId == warehouse.Id);

        Assert.Equal(3m, persistedBalance.OnHandQuantity);
        Assert.Equal(1, movementCount);
    }
}
