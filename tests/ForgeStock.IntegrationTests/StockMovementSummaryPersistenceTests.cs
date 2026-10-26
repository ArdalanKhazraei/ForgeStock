using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class StockMovementSummaryPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAsync_GroupsAndSumsMatchingMovements()
    {
        var product = new Product(
            "SUMMARY-001",
            "Summary product");

        var otherProduct = new Product(
            "SUMMARY-002",
            "Other summary product");

        var warehouse = new Warehouse(
            "SUMMARY-WH-01",
            "Summary warehouse");

        var operationId = Guid.NewGuid();

        var receipt = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            10m,
            "PO-SUMMARY-01",
            operationId);

        var shipment = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Shipment,
            -3m,
            "SO-SUMMARY-01",
            Guid.NewGuid());

        var adjustment = new StockMovement(
            product.Id,
            warehouse.Id,
            StockMovementType.Adjustment,
            -2m,
            "ADJ-SUMMARY-01",
            Guid.NewGuid());

        var otherProductReceipt = new StockMovement(
            otherProduct.Id,
            warehouse.Id,
            StockMovementType.Receipt,
            50m,
            "PO-SUMMARY-02",
            Guid.NewGuid());

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(product, otherProduct);
            seedDb.Warehouses.Add(warehouse);

            seedDb.StockMovements.AddRange(
                receipt,
                shipment,
                adjustment,
                otherProductReceipt);

            await seedDb.SaveChangesAsync();
        }

        var fromUtc = new[]
        {
            receipt.OccurredAtUtc,
            shipment.OccurredAtUtc,
            adjustment.OccurredAtUtc,
            otherProductReceipt.OccurredAtUtc
        }.Min().AddMinutes(-1);

        var toUtc = new[]
        {
            receipt.OccurredAtUtc,
            shipment.OccurredAtUtc,
            adjustment.OccurredAtUtc,
            otherProductReceipt.OccurredAtUtc
        }.Max().AddMinutes(1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockMovementSummaryReadStore(queryDb);

        var result = await store.GetAsync(
            new StockMovementSummaryFilter(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                ProductId: product.Id),
            CancellationToken.None);

        Assert.Equal(fromUtc, result.FromUtc);
        Assert.Equal(toUtc, result.ToUtc);
        Assert.Equal(3, result.TotalMovementCount);
        Assert.Equal(5m, result.NetQuantityDelta);
        Assert.Equal(3, result.ByType.Count);

        var receiptSummary = Assert.Single(
            result.ByType, item => 
                item.Type == StockMovementType.Receipt);

        Assert.Equal(1, receiptSummary.MovementCount);
        Assert.Equal(10m, receiptSummary.QuantityDelta);

        var shipmentSummary = Assert.Single(
            result.ByType, item =>
                item.Type == StockMovementType.Shipment);

        Assert.Equal(1, shipmentSummary.MovementCount);
        Assert.Equal(-3m, shipmentSummary.QuantityDelta);

        var adjustmentSummary = Assert.Single(
            result.ByType, item =>
                item.Type == StockMovementType.Adjustment);

        Assert.Equal(1, adjustmentSummary.MovementCount);
        Assert.Equal(-2m, adjustmentSummary.QuantityDelta);

        Assert.Equal(
            result.ByType
                .OrderBy(item => item.Type)
                .Select(item => item.Type),
            result.ByType.Select(item => item.Type));

        Assert.Empty(queryDb.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAsync_WhenNoMovementsMatch_ReturnsZeroTotals()
    {
        var fromUtc = DateTimeOffset.UtcNow.AddDays(-2);
        var toUtc = DateTimeOffset.UtcNow.AddDays(-1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockMovementSummaryReadStore(queryDb);

        var result = await store.GetAsync(
            new StockMovementSummaryFilter(fromUtc, toUtc),
            CancellationToken.None);

        Assert.Equal(0, result.TotalMovementCount);
        Assert.Equal(0m, result.NetQuantityDelta);
        Assert.Empty(result.ByType);
    }
}