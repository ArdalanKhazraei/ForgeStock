using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class StockTransferConcurrencyTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ConcurrentTransfersFromSameSource_OnlyOneCommitsAllChanges()
    {
        var product = new Product(
            "TRANSFER-CONCURRENCY-001",
            "Transfer Concurrency Product");

        var sourceWarehouse = new Warehouse(
            "TRANSFER-CONCURRENCY-SRC",
            "Transfer Concurrency Source");

        var firstDestination = new Warehouse(
            "TRANSFER-CONCURRENCY-DST-A",
            "Transfer Concurrency Destination A");

        var secondDestination = new Warehouse(
            "TRANSFER-CONCURRENCY-DST-B",
            "Transfer Concurrency Destination B");

        var sourceBalance = new InventoryBalance(
            product.Id,
            sourceWarehouse.Id);
        sourceBalance.ReceiveStock(10m);

        var firstDestinationBalance = new InventoryBalance(
            product.Id,
            firstDestination.Id);

        var secondDestinationBalance = new InventoryBalance(
            product.Id,
            secondDestination.Id);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.AddRange(
                sourceWarehouse,
                firstDestination,
                secondDestination);
            seedDb.InventoryBalances.AddRange(
                sourceBalance,
                firstDestinationBalance,
                secondDestinationBalance);
            await seedDb.SaveChangesAsync();
        }

        // Hold both transactions after reading the same source version so the
        // test reliably exercises a real optimistic-concurrency collision.
        var bothReadSource = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var readersReady = 0;

        async Task<Guid?> AttemptTransferAsync(
            Guid destinationWarehouseId,
            string reference)
        {
            await using var db = _database.CreateDbContext();
            var store = new EfInventoryOperationStore(db);

            try
            {
                return await store.ExecuteInTransactionAsync(
                    async (session, cancellationToken) =>
                    {
                        var currentSource = await session.GetBalanceAsync(
                            product.Id,
                            sourceWarehouse.Id,
                            cancellationToken);

                        var currentDestination = await session.GetBalanceAsync(
                            product.Id,
                            destinationWarehouseId,
                            cancellationToken);

                        Assert.NotNull(currentSource);
                        Assert.NotNull(currentDestination);

                        if (Interlocked.Increment(ref readersReady) == 2)
                        {
                            bothReadSource.TrySetResult(true);
                        }

                        await bothReadSource.Task.WaitAsync(
                            TimeSpan.FromSeconds(15),
                            cancellationToken);

                        currentSource.ShipStock(7m);
                        currentDestination.ReceiveStock(7m);

                        var operationId = Guid.NewGuid();
                        session.AddMovement(new StockMovement(
                            product.Id,
                            sourceWarehouse.Id,
                            StockMovementType.TransferOut,
                            -7m,
                            reference,
                            operationId,
                            destinationWarehouseId));
                        session.AddMovement(new StockMovement(
                            product.Id,
                            destinationWarehouseId,
                            StockMovementType.TransferIn,
                            7m,
                            reference,
                            operationId,
                            sourceWarehouse.Id));

                        await session.SaveChangesAsync(cancellationToken);
                        return operationId;
                    },
                    CancellationToken.None);
            }
            catch (InventoryConcurrencyException)
            {
                // A conflicting transaction must roll back both balances and
                // both movement records as one atomic unit.
                return null;
            }
        }

        var results = await Task.WhenAll(
            AttemptTransferAsync(
                firstDestination.Id,
                "TRANSFER-CONCURRENCY-A"),
            AttemptTransferAsync(
                secondDestination.Id,
                "TRANSFER-CONCURRENCY-B"));

        var successfulOperationId = Assert.Single(
            results, operationId => operationId.HasValue);
        Assert.Single(results, operationId => !operationId.HasValue);

        await using var verifyDb = _database.CreateDbContext();

        var balances = await verifyDb.InventoryBalances
            .AsNoTracking()
            .Where(balance => balance.ProductId == product.Id)
            .ToListAsync();

        var persistedSource = Assert.Single(
            balances, balance =>
                balance.WarehouseId == sourceWarehouse.Id);
        var persistedFirstDestination = Assert.Single(
            balances, balance =>
                balance.WarehouseId == firstDestination.Id);
        var persistedSecondDestination = Assert.Single(
            balances, balance =>
                balance.WarehouseId == secondDestination.Id);

        Assert.Equal(3m, persistedSource.OnHandQuantity);
        Assert.Equal(0m, persistedSource.ReservedQuantity);
        Assert.Equal(10m, balances.Sum(balance => balance.OnHandQuantity));
        Assert.Contains(
            persistedFirstDestination.OnHandQuantity,
            new[] { 0m, 7m });
        Assert.Contains(
            persistedSecondDestination.OnHandQuantity,
            new[] { 0m, 7m });
        Assert.Equal(
            7m,
            persistedFirstDestination.OnHandQuantity
                + persistedSecondDestination.OnHandQuantity);

        var movements = await verifyDb.StockMovements
            .AsNoTracking()
            .Where(movement => movement.ProductId == product.Id)
            .ToListAsync();

        Assert.Equal(2, movements.Count);
        Assert.All(movements, movement =>
            Assert.Equal(successfulOperationId!.Value, movement.OperationId));

        var outbound = Assert.Single(movements, movement =>
            movement.Type == StockMovementType.TransferOut);
        var inbound = Assert.Single(movements, movement =>
            movement.Type == StockMovementType.TransferIn);

        Assert.Equal(-7m, outbound.QuantityDelta);
        Assert.Equal(7m, inbound.QuantityDelta);
        Assert.Equal(sourceWarehouse.Id, outbound.WarehouseId);
        Assert.Equal(outbound.RelatedWarehouseId, inbound.WarehouseId);
        Assert.Equal(inbound.RelatedWarehouseId, outbound.WarehouseId);
        Assert.Equal(outbound.Reference, inbound.Reference);
    }
}
