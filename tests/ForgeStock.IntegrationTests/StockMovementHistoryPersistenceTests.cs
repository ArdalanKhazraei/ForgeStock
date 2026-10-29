using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class StockMovementHistoryPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListAsync_AppliesCombinedFiltersAndPaginatesInStableOrder()
    {
        var product = new Product(
            "MOV-HISTORY-001",
            "Movement History Product");

        var otherProduct = new Product(
            "MOV-HISTORY-002",
            "Other Movement History Product");

        var warehouse = new Warehouse(
            "MOV-HISTORY-WH",
            "Movement History Warehouse");

        var operationId = Guid.NewGuid();

        var fromUtc = DateTimeOffset.UtcNow.AddMinutes(-1);

        var firstMatchingMovement = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            5m,
            "PO-100",
            operationId);

        var secondMatchingMovement = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            8m,
            "PO-100",
            operationId);

        var wrongTypeMovement = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Shipment,
            -2m,
            "SO-200",
            Guid.NewGuid());

        var wrongProductMovement = new StockMovement(
            otherProduct.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            3m,
            "PO-100",
            operationId);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(product, otherProduct);
            seedDb.Warehouses.Add(warehouse);

            seedDb.StockMovements.AddRange(
                firstMatchingMovement,
                secondMatchingMovement,
                wrongTypeMovement,
                wrongProductMovement);

            await seedDb.SaveChangesAsync();
        }

        var toUtc = DateTimeOffset.UtcNow.AddMinutes(1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockMovementHistoryReadStore(queryDb);

        var firstPage = await store.ListAsync(
            new StockMovementHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Type: StockMovementType.Receipt,
                Reference: " PO-100 ",
                OperationId: operationId,
                OccurredFromUtc: fromUtc,
                OccurredToUtc: toUtc,
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        Assert.Equal(2, firstPage.TotalCount);
        Assert.Equal(1, firstPage.TotalPages);
        Assert.Equal(2, firstPage.Items.Count);

        Assert.All(
            firstPage.Items,
            item =>
            {
                Assert.Equal(product.Id, item.ProductId);
                Assert.Equal(warehouse.Id, item.WarehouseId);
                Assert.Equal(StockMovementType.Receipt, item.Type);
                Assert.Equal("PO-100", item.Reference);
                Assert.Equal(operationId, item.OperationId);
                Assert.InRange(item.OccurredAtUtc, fromUtc, toUtc);
            });

        Assert.Equal(
            firstPage.Items
                .OrderByDescending(item => item.OccurredAtUtc)
                .ThenByDescending(item => item.Id)
                .Select(item => item.Id),
            firstPage.Items.Select(item => item.Id));

        var secondPage = await store.ListAsync(
            new StockMovementHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Type: StockMovementType.Receipt,
                Reference: "PO-100",
                OperationId: operationId,
                OccurredFromUtc: fromUtc,
                OccurredToUtc: toUtc,
                Page: 2,
                PageSize: 1),
            CancellationToken.None);

        Assert.Equal(2, secondPage.TotalCount);
        Assert.Equal(2, secondPage.TotalPages);
        Assert.Single(secondPage.Items);

        Assert.Equal(
            firstPage.Items[1].Id,
            secondPage.Items[0].Id);

        Assert.Empty(queryDb.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ListAsync_WhenNoMovementsMatch_ReturnsEmptyPage()
    {
        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockMovementHistoryReadStore(queryDb);

        var result = await store.ListAsync(
            new StockMovementHistoryFilter(
                ProductId: Guid.NewGuid(),
                Page: 1,
                PageSize: 20),
            CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
    }
}
