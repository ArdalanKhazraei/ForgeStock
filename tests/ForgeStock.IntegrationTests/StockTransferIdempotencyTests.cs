
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class StockTransferIdempotencyTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RepeatedOperationId_ReplaysWithoutTransferringTwice()
    {
        var (product, source, destination) = await SeedAsync();
        var operationId = Guid.NewGuid();

        await using (var db = _database.CreateDbContext())
        {
            var service = new StockTransferService(
                new EfInventoryOperationStore(db));

            var first = await service.TransferAsync(
                CreateInput(product, source, destination, operationId));

            var replay = await service.TransferAsync(
                CreateInput(product, source, destination, operationId));

            Assert.True(first.IsSuccess, first.Error);
            Assert.True(replay.IsSuccess, replay.Error);

            Assert.Equal(
                first.Value!.OperationId,
                replay.Value!.OperationId);

            Assert.Equal(
                first.Value.OutboundMovementId,
                replay.Value.OutboundMovementId);

            Assert.Equal(
                first.Value.InboundMovementId,
                replay.Value.InboundMovementId);
        }

        await AssertPersistedTransferAsync(
            product.Id,
            source.Id,
            destination.Id,
            operationId,
            expectedSourceQuantity: 7m,
            expectedDestinationQuantity: 3m);
    }

    [Fact]
    public async Task ReusingOperationIdForDifferentDestination_ReturnsConflict()
    {
        var (product, source, destination) = await SeedAsync();

        var otherDestination = new Warehouse(
            "TRANSFER-IDEMPOTENCY-OTHER",
            "Other Destination");

        await using (var db = _database.CreateDbContext())
        {
            db.Warehouses.Add(otherDestination);
            await db.SaveChangesAsync();
        }

        var operationId = Guid.NewGuid();

        await using (var db = _database.CreateDbContext())
        {
            var service = new StockTransferService(
                new EfInventoryOperationStore(db));

            var first = await service.TransferAsync(
                CreateInput(product, source, destination, operationId));

            var second = await service.TransferAsync(
                CreateInput(
                    product,
                    source,
                    otherDestination,
                    operationId));

            Assert.True(first.IsSuccess, first.Error);

            Assert.Equal(
                UseCaseStatus.Conflict,
                second.Status);
        }

        await AssertPersistedTransferAsync(
            product.Id,
            source.Id,
            destination.Id,
            operationId,
            expectedSourceQuantity: 7m,
            expectedDestinationQuantity: 3m);

        await using var verifyDb = _database.CreateDbContext();

        var otherBalance = await verifyDb.InventoryBalances
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.ProductId == product.Id
                     && item.WarehouseId == otherDestination.Id);

        Assert.Null(otherBalance);
    }

    [Fact]
    public async Task ConcurrentRequestsWithSameOperationId_TransferOnlyOnce()
    {
        var (product, source, destination) = await SeedAsync();
        var operationId = Guid.NewGuid();

        async Task<UseCaseResult<StockTransferOutput>> ExecuteAsync()
        {
            await using var db = _database.CreateDbContext();

            var service = new StockTransferService(
                new EfInventoryOperationStore(db));

            return await service.TransferAsync(
                CreateInput(product, source, destination, operationId));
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
            results[0].Value.OutboundMovementId,
            results[1].Value.OutboundMovementId);

        Assert.Equal(
            results[0].Value.InboundMovementId,
            results[1].Value.InboundMovementId);

        await AssertPersistedTransferAsync(
            product.Id,
            source.Id,
            destination.Id,
            operationId,
            expectedSourceQuantity: 7m,
            expectedDestinationQuantity: 3m);
    }

    private async Task AssertPersistedTransferAsync(
        Guid productId,
        Guid sourceWarehouseId,
        Guid destinationWarehouseId,
        Guid operationId,
        decimal expectedSourceQuantity,
        decimal expectedDestinationQuantity)
    {
        await using var db = _database.CreateDbContext();

        var sourceBalance = await db.InventoryBalances
            .AsNoTracking()
            .SingleAsync(
                item => item.ProductId == productId
                     && item.WarehouseId == sourceWarehouseId);

        var destinationBalance = await db.InventoryBalances
            .AsNoTracking()
            .SingleAsync(
                item => item.ProductId == productId
                     && item.WarehouseId == destinationWarehouseId);

        Assert.Equal(
            expectedSourceQuantity,
            sourceBalance.OnHandQuantity);

        Assert.Equal(
            expectedDestinationQuantity,
            destinationBalance.OnHandQuantity);

        var movements = await db.StockMovements
            .AsNoTracking()
            .Where(item => item.OperationId == operationId)
            .ToListAsync();

        Assert.Equal(2, movements.Count);

        Assert.Single(movements,
            item => item.Type == StockMovementType.TransferOut);

        Assert.Single(movements,
            item => item.Type == StockMovementType.TransferIn);

        Assert.Equal(
            1,
            await db.StockOperationIdempotencyRecords
                .CountAsync(item => item.OperationId == operationId));
    }

    private async Task<(Product Product, Warehouse Source, Warehouse Destination)>
        SeedAsync()
    {
        var product = new Product(
            $"TRANSFER-IDEM-{Guid.NewGuid():N}",
            "Transfer Idempotency Product");

        var source = new Warehouse(
            $"TRANSFER-SRC-{Guid.NewGuid():N}",
            "Transfer Source");

        var destination = new Warehouse(
            $"TRANSFER-DST-{Guid.NewGuid():N}",
            "Transfer Destination");

        var balance = new InventoryBalance(
            product.Id,
            source.Id);

        balance.ReceiveStock(10m);

        await using var db = _database.CreateDbContext();

        db.Products.Add(product);
        db.Warehouses.AddRange(source, destination);
        db.InventoryBalances.Add(balance);

        await db.SaveChangesAsync();

        return (product, source, destination);
    }

    private static TransferStockInput CreateInput(
        Product product,
        Warehouse source,
        Warehouse destination,
        Guid operationId) =>
        new(
            product.Id,
            source.Id,
            destination.Id,
            3m,
            "TRANSFER-IDEMPOTENCY-TEST",
            operationId);
}
