
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryBalanceCreationConcurrencyTests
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
    public async Task ConcurrentReceipts_WhenBalanceDoesNotExist_CreateOnlyOneBalance()
    {
        var product = new Product(
            "BALANCE-CREATE-CONCURRENCY-001",
            "Balance Creation Concurrency Test Product");

        var warehouse = new Warehouse(
            "BALANCE-CREATE-WH",
            "Balance Creation Concurrency Test Warehouse");

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);

            await seedDb.SaveChangesAsync();
        }

        var bothReadMissingBalance = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var readersReady = 0;

        async Task<bool> AttemptReceiptAsync(Guid operationId)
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

                        Assert.Null(currentBalance);

                        if (Interlocked.Increment(ref readersReady) == 2)
                        {
                            bothReadMissingBalance.TrySetResult(true);
                        }

                        await bothReadMissingBalance.Task.WaitAsync(
                            cancellationToken);

                        var newBalance = new InventoryBalance(
                            product.Id,
                            warehouse.Id);

                        newBalance.ReceiveStock(5m);

                        // Assumes the session exposes AddBalance.
                        session.AddBalance(newBalance);

                        session.AddMovement(
                            new StockMovement(
                                product.Id,
                                warehouse.Id,
                                StockMovementType.Receipt,
                                5m,
                                $"BALANCE-CREATE-{operationId:N}",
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
                // The unique-index violation is translated into an
                // application-level inventory concurrency conflict.
                return false;
            }
        }

        var results = await Task.WhenAll(
            AttemptReceiptAsync(Guid.NewGuid()),
            AttemptReceiptAsync(Guid.NewGuid()));

        Assert.Equal(1, results.Count(succeeded => succeeded));
        Assert.Equal(1, results.Count(succeeded => !succeeded));

        await using var verifyDb = _database.CreateDbContext();

        var persistedBalances = await verifyDb.InventoryBalances
            .AsNoTracking()
            .Where(balance =>
                balance.ProductId == product.Id
                && balance.WarehouseId == warehouse.Id)
            .ToListAsync();

        var persistedMovements = await verifyDb.StockMovements
            .AsNoTracking()
            .Where(movement =>
                movement.ProductId == product.Id
                && movement.WarehouseId == warehouse.Id)
            .ToListAsync();

        var persistedBalance = Assert.Single(persistedBalances);
        var persistedMovement = Assert.Single(persistedMovements);

        Assert.Equal(5m, persistedBalance.OnHandQuantity);
        Assert.Equal(StockMovementType.Receipt, persistedMovement.Type);
        Assert.Equal(5m, persistedMovement.QuantityDelta);
    }
}
