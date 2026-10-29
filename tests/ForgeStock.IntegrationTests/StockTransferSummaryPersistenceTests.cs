using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class StockTransferSummaryPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAsync_CountsEachTransferOnceAndGroupsByRoute()
    {
        var product = new Product(
            "TRANSFER-SUMMARY-001",
            "Transfer summary product");

        var otherProduct = new Product(
            "TRANSFER-SUMMARY-002",
            "Other transfer summary product");

        var warehouseA = new Warehouse(
            "TRANSFER-SUMMARY-A",
            "Transfer summary warehouse A");

        var warehouseB = new Warehouse(
            "TRANSFER-SUMMARY-B",
            "Transfer summary warehouse B");

        var warehouseC = new Warehouse(
            "TRANSFER-SUMMARY-C",
            "Transfer summary warehouse C");

        var firstOperationId = Guid.NewGuid();
        var secondOperationId = Guid.NewGuid();
        var thirdOperationId = Guid.NewGuid();
        var otherProductOperationId = Guid.NewGuid();

        var movements = new[]
        {
            // Product 1: A -> B, quantity 4.
            new StockMovement(
                product.Id,
                warehouseA.Id,
                StockMovementType.TransferOut,
                -4m,
                "TRANSFER-SUMMARY-AB-1",
                firstOperationId,
                warehouseB.Id),

            new StockMovement(
                product.Id,
                warehouseB.Id,
                StockMovementType.TransferIn,
                4m,
                "TRANSFER-SUMMARY-AB-1",
                firstOperationId,
                warehouseA.Id),

            // Product 1: A -> B, quantity 2.
            new StockMovement(
                product.Id,
                warehouseA.Id,
                StockMovementType.TransferOut,
                -2m,
                "TRANSFER-SUMMARY-AB-2",
                secondOperationId,
                warehouseB.Id),

            new StockMovement(
                product.Id,
                warehouseB.Id,
                StockMovementType.TransferIn,
                2m,
                "TRANSFER-SUMMARY-AB-2",
                secondOperationId,
                warehouseA.Id),

            // Product 1: B -> C, quantity 3.
            new StockMovement(
                product.Id,
                warehouseB.Id,
                StockMovementType.TransferOut,
                -3m,
                "TRANSFER-SUMMARY-BC-1",
                thirdOperationId,
                warehouseC.Id),

            new StockMovement(
                product.Id,
                warehouseC.Id,
                StockMovementType.TransferIn,
                3m,
                "TRANSFER-SUMMARY-BC-1",
                thirdOperationId,
                warehouseB.Id),

            // Other product: A -> B, quantity 100.
            new StockMovement(
                otherProduct.Id,
                warehouseA.Id,
                StockMovementType.TransferOut,
                -100m,
                "TRANSFER-SUMMARY-OTHER",
                otherProductOperationId,
                warehouseB.Id),

            new StockMovement(
                otherProduct.Id,
                warehouseB.Id,
                StockMovementType.TransferIn,
                100m,
                "TRANSFER-SUMMARY-OTHER",
                otherProductOperationId,
                warehouseA.Id)
        };

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(product, otherProduct);
            seedDb.Warehouses.AddRange(
                warehouseA,
                warehouseB,
                warehouseC);

            seedDb.StockMovements.AddRange(movements);

            await seedDb.SaveChangesAsync();
        }

        var fromUtc = movements
            .Min(movement => movement.OccurredAtUtc)
            .AddMinutes(-1);

        var toUtc = movements
            .Max(movement => movement.OccurredAtUtc)
            .AddMinutes(1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockTransferSummaryReadStore(queryDb);

        var result = await store.GetAsync(
            new StockTransferSummaryFilter(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                ProductId: product.Id),
            CancellationToken.None);

        Assert.Equal(fromUtc, result.FromUtc);
        Assert.Equal(toUtc, result.ToUtc);

        // Three logical transfers, not six paired movement records.
        Assert.Equal(3, result.TotalTransferCount);
        Assert.Equal(9m, result.TotalQuantity);
        Assert.Equal(2, result.ByRoute.Count);

        var routeAB = Assert.Single(
            result.ByRoute,
            route =>
                route.SourceWarehouseId == warehouseA.Id
                && route.DestinationWarehouseId == warehouseB.Id);

        Assert.Equal(2, routeAB.TransferCount);
        Assert.Equal(6m, routeAB.TotalQuantity);

        var routeBC = Assert.Single(
            result.ByRoute,
            route =>
                route.SourceWarehouseId == warehouseB.Id
                && route.DestinationWarehouseId == warehouseC.Id);

        Assert.Equal(1, routeBC.TransferCount);
        Assert.Equal(3m, routeBC.TotalQuantity);

        // Route filters are applied to the source warehouse.
        var sourceFiltered = await store.GetAsync(
            new StockTransferSummaryFilter(
                fromUtc,
                toUtc,
                ProductId: product.Id,
                SourceWarehouseId: warehouseA.Id),
            CancellationToken.None);

        Assert.Equal(2, sourceFiltered.TotalTransferCount);
        Assert.Equal(6m, sourceFiltered.TotalQuantity);
        Assert.All(
            sourceFiltered.ByRoute,
            route => Assert.Equal(
                warehouseA.Id,
                route.SourceWarehouseId));

        // Destination filters are applied to the related warehouse.
        var destinationFiltered = await store.GetAsync(
            new StockTransferSummaryFilter(
                fromUtc,
                toUtc,
                ProductId: product.Id,
                DestinationWarehouseId: warehouseB.Id),
            CancellationToken.None);

        Assert.Equal(2, destinationFiltered.TotalTransferCount);
        Assert.Equal(6m, destinationFiltered.TotalQuantity);
        Assert.All(
            destinationFiltered.ByRoute,
            route => Assert.Equal(
                warehouseB.Id,
                route.DestinationWarehouseId));

        Assert.Empty(queryDb.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAsync_WhenNoTransfersMatch_ReturnsZeroTotals()
    {
        var fromUtc = DateTimeOffset.UtcNow.AddDays(-2);
        var toUtc = DateTimeOffset.UtcNow.AddDays(-1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockTransferSummaryReadStore(queryDb);

        var result = await store.GetAsync(
            new StockTransferSummaryFilter(fromUtc, toUtc),
            CancellationToken.None);

        Assert.Equal(0, result.TotalTransferCount);
        Assert.Equal(0m, result.TotalQuantity);
        Assert.Empty(result.ByRoute);
    }
}
