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

    [Fact]
    public async Task RepeatedOperationId_ReplaysWithoutApplyingStockTwice()
    {
        var (product, warehouse) = await SeedAsync();
        var operationId = Guid.NewGuid();

        await using (var db = _database.CreateDbContext())
        {
            var service = new InventoryOperationService(
                new EfInventoryOperationStore(db));

            var first = await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    3m,
                    "IDEMPOTENT-RECEIPT",
                    operationId));

            var replay = await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    3m,
                    "IDEMPOTENT-RECEIPT",
                    operationId));

            Assert.True(first.IsSuccess, first.Error);
            Assert.True(replay.IsSuccess, replay.Error);
            Assert.Equal(first.Value!.OperationId, replay.Value!.OperationId);
            Assert.Equal(first.Value.MovementId, replay.Value.MovementId);
        }

        await using var verifyDb = _database.CreateDbContext();

        var balance = await verifyDb.InventoryBalances
            .AsNoTracking()
            .SingleAsync(
                item => item.ProductId == product.Id
                    && item.WarehouseId == warehouse.Id);

        Assert.Equal(3m, balance.OnHandQuantity);

        Assert.Equal(
            1,
            await verifyDb.StockMovements
                .CountAsync(item => item.OperationId == operationId));

        Assert.Equal(
            1,
            await verifyDb.StockOperationIdempotencyRecords
                .CountAsync(item => item.OperationId == operationId));
    }

    [Fact]
    public async Task ReusingOperationIdForDifferentRequest_ReturnsConflict()
    {
        var (product, warehouse) = await SeedAsync();
        var operationId = Guid.NewGuid();

        await using (var db = _database.CreateDbContext())
        {
            var service = new InventoryOperationService(
                new EfInventoryOperationStore(db));

            var first = await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    3m,
                    "IDEMPOTENCY-MISMATCH",
                    operationId));

            var second = await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    4m,
                    "IDEMPOTENCY-MISMATCH",
                    operationId));

            Assert.True(first.IsSuccess, first.Error);
            Assert.Equal(
                ForgeStock.Application.Common.UseCaseStatus.Conflict,
                second.Status);
        }

        await using var verifyDb = _database.CreateDbContext();

        var balance = await verifyDb.InventoryBalances
            .AsNoTracking()
            .SingleAsync(
                item => item.ProductId == product.Id
                    && item.WarehouseId == warehouse.Id);

        Assert.Equal(3m, balance.OnHandQuantity);

        Assert.Equal(
            1,
            await verifyDb.StockMovements
                .CountAsync(item => item.OperationId == operationId));
    }

    [Fact]
    public async Task ConcurrentRequestsWithSameOperationId_ApplyStockOnlyOnce()
    {
        var (product, warehouse) = await SeedAsync();
        var operationId = Guid.NewGuid();

        async Task<ForgeStock.Application.Common.UseCaseResult<
            InventoryOperationOutput>> ExecuteAsync()
        {
            await using var db = _database.CreateDbContext();

            var service = new InventoryOperationService(
                new EfInventoryOperationStore(db));

            return await service.ReceiveAsync(
                new ReceiveStockInput(
                    product.Id,
                    warehouse.Id,
                    3m,
                    "IDEMPOTENCY-CONCURRENT",
                    operationId));
        }

        var results = await Task.WhenAll(
            ExecuteAsync(),
            ExecuteAsync());

        Assert.All(results, result =>
            Assert.True(result.IsSuccess, result.Error));

        Assert.Equal(
            results[0].Value!.OperationId,
            results[1].Value!.OperationId);

        Assert.Equal(
            results[0].Value.MovementId,
            results[1].Value.MovementId);

        await using var verifyDb = _database.CreateDbContext();

        var balance = await verifyDb.InventoryBalances
            .AsNoTracking()
            .SingleAsync(
                item => item.ProductId == product.Id
                    && item.WarehouseId == warehouse.Id);

        Assert.Equal(3m, balance.OnHandQuantity);

        Assert.Equal(
            1,
            await verifyDb.StockMovements
                .CountAsync(item => item.OperationId == operationId));

        Assert.Equal(
            1,
            await verifyDb.StockOperationIdempotencyRecords
                .CountAsync(item => item.OperationId == operationId));
    }

    private async Task<(Product Product, Warehouse Warehouse)> SeedAsync()
    {
        var product = new Product(
            "IDEMPOTENCY-BATCH2-001",
            "Idempotency Batch 2 Product");

        var warehouse = new Warehouse(
            "IDEMPOTENCY-BATCH2-WH",
            "Idempotency Batch 2 Warehouse");

        await using var db = _database.CreateDbContext();

        db.Products.Add(product);
        db.Warehouses.Add(warehouse);

        await db.SaveChangesAsync();

        return (product, warehouse);
    }
}
