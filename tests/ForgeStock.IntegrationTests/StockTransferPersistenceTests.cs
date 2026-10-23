using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class StockTransferPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task TransferAsync_PersistsBothBalancesAndPairedMovements()
    {
        var product = new Product("TRANSFER-PERSIST-001", "Transfer Persistence Product");
        var sourceWarehouse = new Warehouse("TRANSFER-SRC", "Transfer Source");
        var destinationWarehouse = new Warehouse("TRANSFER-DST", "Transfer Destination");

        var sourceBalance = new InventoryBalance(product.Id, sourceWarehouse.Id);
        sourceBalance.ReceiveStock(10m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.AddRange(sourceWarehouse, destinationWarehouse);
            seedDb.InventoryBalances.Add(sourceBalance);
            await seedDb.SaveChangesAsync();
        }

        const string reference = "TRANSFER-PERSIST-REF";
        StockTransferOutput output;

        await using (var operationDb = _database.CreateDbContext())
        {
            var service = new StockTransferService(
                new EfInventoryOperationStore(operationDb));

            var result = await service.TransferAsync(
                new TransferStockInput(
                    product.Id,
                    sourceWarehouse.Id,
                    destinationWarehouse.Id,
                    4m,
                    reference));

            Assert.True(result.IsSuccess);
            output = Assert.IsType<StockTransferOutput>(result.Value);
        }

        await using var verifyDb = _database.CreateDbContext();

        var balances = await verifyDb.InventoryBalances
            .AsNoTracking()
            .Where(balance =>
                balance.ProductId == product.Id
                && (balance.WarehouseId == sourceWarehouse.Id
                    || balance.WarehouseId == destinationWarehouse.Id))
            .ToListAsync();

        var sourcePersisted = Assert.Single(
            balances.Where(balance => balance.WarehouseId == sourceWarehouse.Id));
        var destinationPersisted = Assert.Single(
            balances.Where(balance => balance.WarehouseId == destinationWarehouse.Id));

        Assert.Equal(6m, sourcePersisted.OnHandQuantity);
        Assert.Equal(4m, destinationPersisted.OnHandQuantity);
        Assert.Equal(0m, sourcePersisted.ReservedQuantity);
        Assert.Equal(0m, destinationPersisted.ReservedQuantity);

        var movements = await verifyDb.StockMovements
            .AsNoTracking()
            .Where(movement => movement.OperationId == output.OperationId)
            .OrderBy(movement => movement.Type)
            .ToListAsync();

        Assert.Equal(2, movements.Count);

        var inbound = Assert.Single(
            movements.Where(movement => movement.Type == StockMovementType.TransferIn));
        var outbound = Assert.Single(
            movements.Where(movement => movement.Type == StockMovementType.TransferOut));

        Assert.Equal(output.InboundMovementId, inbound.Id);
        Assert.Equal(output.OutboundMovementId, outbound.Id);
        Assert.Equal(product.Id, inbound.ProductId);
        Assert.Equal(product.Id, outbound.ProductId);
        Assert.Equal(destinationWarehouse.Id, inbound.WarehouseId);
        Assert.Equal(sourceWarehouse.Id, outbound.WarehouseId);
        Assert.Equal(sourceWarehouse.Id, inbound.RelatedWarehouseId);
        Assert.Equal(destinationWarehouse.Id, outbound.RelatedWarehouseId);
        Assert.Equal(4m, inbound.QuantityDelta);
        Assert.Equal(-4m, outbound.QuantityDelta);
        Assert.Equal(reference, inbound.Reference);
        Assert.Equal(reference, outbound.Reference);
        Assert.Equal(output.OperationId, inbound.OperationId);
        Assert.Equal(output.OperationId, outbound.OperationId);
        Assert.Equal(TimeSpan.Zero, inbound.OccurredAtUtc.Offset);
        Assert.Equal(TimeSpan.Zero, outbound.OccurredAtUtc.Offset);
    }

    [Fact]
    public async Task TransferAsync_WhenTransferInInsertFails_RollsBackBalancesAndMovements()
    {
        var product = new Product("TRANSFER-ROLLBACK-001", "Transfer Rollback Product");
        var sourceWarehouse = new Warehouse("TRANSFER-ROLLBACK-SRC", "Transfer Rollback Source");
        var destinationWarehouse = new Warehouse("TRANSFER-ROLLBACK-DST", "Transfer Rollback Destination");

        var sourceBalance = new InventoryBalance(product.Id, sourceWarehouse.Id);
        sourceBalance.ReceiveStock(10m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.AddRange(sourceWarehouse, destinationWarehouse);
            seedDb.InventoryBalances.Add(sourceBalance);
            await seedDb.SaveChangesAsync();
        }

        const string reference = "TRANSFER-ROLLBACK-REF";

        try
        {
            await using (var triggerDb = _database.CreateDbContext())
            {
                await triggerDb.Database.ExecuteSqlRawAsync(
                    """
                    CREATE OR REPLACE FUNCTION inventory.test_reject_transfer_in()
                    RETURNS trigger
                    LANGUAGE plpgsql
                    AS $$
                    BEGIN
                        IF NEW."Type" = 4 THEN
                            RAISE EXCEPTION 'Simulated transfer-in persistence failure';
                        END IF;
                        RETURN NEW;
                    END;
                    $$;
                    """);

                await triggerDb.Database.ExecuteSqlRawAsync(
                    """
                    CREATE TRIGGER trg_test_reject_transfer_in
                    BEFORE INSERT ON inventory.stock_movements
                    FOR EACH ROW
                    EXECUTE FUNCTION inventory.test_reject_transfer_in();
                    """);
            }

            await using var operationDb = _database.CreateDbContext();
            var service = new StockTransferService(
                new EfInventoryOperationStore(operationDb));

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                service.TransferAsync(
                    new TransferStockInput(
                        product.Id,
                        sourceWarehouse.Id,
                        destinationWarehouse.Id,
                        4m,
                        reference)));
        }
        finally
        {
            await using var cleanupDb = _database.CreateDbContext();
            await cleanupDb.Database.ExecuteSqlRawAsync(
                """
                DROP TRIGGER IF EXISTS trg_test_reject_transfer_in
                    ON inventory.stock_movements;
                DROP FUNCTION IF EXISTS inventory.test_reject_transfer_in();
                """);
        }

        await using var verifyDb = _database.CreateDbContext();

        var persistedSource = await verifyDb.InventoryBalances
            .AsNoTracking()
            .SingleAsync(balance =>
                balance.ProductId == product.Id
                && balance.WarehouseId == sourceWarehouse.Id);

        var persistedDestination = await verifyDb.InventoryBalances
            .AsNoTracking()
            .Where(balance =>
                balance.ProductId == product.Id
                && balance.WarehouseId == destinationWarehouse.Id)
            .SingleOrDefaultAsync();

        var movementCount = await verifyDb.StockMovements
            .CountAsync(movement => movement.Reference == reference);

        Assert.Equal(10m, persistedSource.OnHandQuantity);
        Assert.Null(persistedDestination);
        Assert.Equal(0, movementCount);
    }
}