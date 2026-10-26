
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class StockMovementTrendsPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAsync_GroupsByUtcDayAppliesFiltersAndExcludesToUtc()
    {
        var product = new Product(
            "TRENDS-001",
            "Trends product");

        var otherProduct = new Product(
            "TRENDS-002",
            "Other trends product");

        var warehouse = new Warehouse(
            "TRENDS-WH-01",
            "Trends warehouse");

        var otherWarehouse = new Warehouse(
            "TRENDS-WH-02",
            "Other trends warehouse");

        var receiptDayOne = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            10m,
            "TRENDS-PO-01",
            Guid.NewGuid());

        var shipmentDayOne = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Shipment,
            -3m,
            "TRENDS-SO-01",
            Guid.NewGuid());

        var receiptDayThree = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            7m,
            "TRENDS-PO-02",
            Guid.NewGuid());

        var boundaryReceipt = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            100m,
            "TRENDS-PO-BOUNDARY",
            Guid.NewGuid());

        var otherProductReceipt = new StockMovement(
            otherProduct.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            50m,
            "TRENDS-PO-OTHER-PRODUCT",
            Guid.NewGuid());

        var otherWarehouseReceipt = new StockMovement(
            product.Id,
            otherWarehouse.Id,
            StockMovementType.Receipt,
            60m,
            "TRENDS-PO-OTHER-WAREHOUSE",
            Guid.NewGuid());

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(product, otherProduct);
            seedDb.Warehouses.AddRange(warehouse, otherWarehouse);

            seedDb.StockMovements.AddRange(
                receiptDayOne,
                shipmentDayOne,
                receiptDayThree,
                boundaryReceipt,
                otherProductReceipt,
                otherWarehouseReceipt);

            await seedDb.SaveChangesAsync();
        }

        var fromUtc = new DateTimeOffset(
            2026, 10, 10, 0, 0, 0, TimeSpan.Zero);

        var dayOne = fromUtc.AddHours(10);
        var dayOneShipment = fromUtc.AddHours(12);
        var dayTwoOtherProduct = fromUtc.AddDays(1).AddHours(9);
        var dayTwoOtherWarehouse = fromUtc.AddDays(1).AddHours(10);
        var dayThree = fromUtc.AddDays(2).AddHours(8);
        var toUtc = fromUtc.AddDays(3);

        await SetOccurredAtAsync(
            receiptDayOne.Id, dayOne);

        await SetOccurredAtAsync(
            shipmentDayOne.Id, dayOneShipment);

        await SetOccurredAtAsync(
            otherProductReceipt.Id, dayTwoOtherProduct);

        await SetOccurredAtAsync(
            otherWarehouseReceipt.Id, dayTwoOtherWarehouse);

        await SetOccurredAtAsync(
            receiptDayThree.Id, dayThree);

        // A half-open range must exclude this movement.
        await SetOccurredAtAsync(
            boundaryReceipt.Id, toUtc);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockMovementTrendsReadStore(queryDb);

        var result = await store.GetAsync(
            new StockMovementTrendsFilter(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                ProductId: product.Id,
                WarehouseId: warehouse.Id),
            CancellationToken.None);

        Assert.Equal(fromUtc, result.FromUtc);
        Assert.Equal(toUtc, result.ToUtc);
        Assert.Equal(3, result.Buckets.Count);

        var firstDay = result.Buckets[0];

        Assert.Equal(fromUtc, firstDay.BucketStartUtc);
        Assert.Equal(1, firstDay.ReceiptCount);
        Assert.Equal(10m, firstDay.ReceivedQuantity);
        Assert.Equal(1, firstDay.ShipmentCount);
        Assert.Equal(3m, firstDay.ShippedQuantity);

        var secondDay = result.Buckets[1];

        Assert.Equal(fromUtc.AddDays(1), secondDay.BucketStartUtc);
        Assert.Equal(0, secondDay.ReceiptCount);
        Assert.Equal(0m, secondDay.ReceivedQuantity);
        Assert.Equal(0, secondDay.ShipmentCount);
        Assert.Equal(0m, secondDay.ShippedQuantity);

        var thirdDay = result.Buckets[2];

        Assert.Equal(fromUtc.AddDays(2), thirdDay.BucketStartUtc);
        Assert.Equal(1, thirdDay.ReceiptCount);
        Assert.Equal(7m, thirdDay.ReceivedQuantity);
        Assert.Equal(0, thirdDay.ShipmentCount);
        Assert.Equal(0m, thirdDay.ShippedQuantity);

        Assert.Empty(queryDb.ChangeTracker.Entries());
    }

    private async Task SetOccurredAtAsync(
        Guid movementId,
        DateTimeOffset occurredAtUtc)
    {
        await using var db = _database.CreateDbContext();

        await db.StockMovements
            .Where(movement => movement.Id == movementId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    movement => movement.OccurredAtUtc,
                    occurredAtUtc));
    }
}
